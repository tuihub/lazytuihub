using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Games;

[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Statements interpolate only validated DAO table names from PluginDb. All values use parameters."
)]
[SuppressMessage(
    "Major Code Smell",
    "S2077:Formatting SQL queries is security-sensitive",
    Justification = "PluginDb emits validated ASCII table names and commands bind all runtime values."
)]
internal sealed partial class GameLibrary(PluginDb db, GameIdIndex index, IWebEventBroadcaster? broadcaster = null)
    : IGameReferenceLookup
{
    private const string Collection = GamesPlugin.Group;
    private const string GameId = "$id";
    private readonly string games = db.Table("library");
    private readonly string sources = db.Table("sources");
    private readonly string sessions = db.Table("sessions");
    private readonly string installations = db.Table("installations");
    private readonly string observations = db.Table("observations");

    internal static (MigrationStep Versioned, RepeatableMigration View) Schema(PluginDb db)
    {
        var gamesTable = db.Table("library");
        var sourcesTable = db.Table("sources");
        var originsTable = db.Table("connections");
        var holdingsTable = db.Table("inventory");
        var installationsTable = db.Table("installations");
        var observationsView = db.Table("observations");
        var activityTable = db.Table("activity");
        var overridesTable = db.Table("overrides");
        var sessionsTable = db.Table("sessions");
        var physicalIdx = db.Index("installations", "physical");
        var externalIdx = db.Index("inventory", "external");

        var versioned = MigrationStep.Sql(
            "20261213_01_games",
            $"""
            CREATE TABLE {gamesTable} (
                account TEXT NOT NULL, id TEXT NOT NULL, title TEXT NOT NULL, categories TEXT NOT NULL DEFAULT '[]',
                PRIMARY KEY(account, id)
            );
            CREATE TABLE {sourcesTable} (
                account TEXT NOT NULL, provider TEXT NOT NULL, external_id TEXT NOT NULL, game TEXT NOT NULL, metadata TEXT NOT NULL,
                PRIMARY KEY(account, provider, external_id, game)
            );
            CREATE TABLE {originsTable} (
                account TEXT NOT NULL, id TEXT NOT NULL, provider TEXT NOT NULL, external TEXT NOT NULL, label TEXT NOT NULL,
                local INTEGER NOT NULL, connected INTEGER NOT NULL, credential TEXT, synced TEXT, revision INTEGER NOT NULL,
                PRIMARY KEY(account,id), UNIQUE(account,provider,external,local)
            );
            CREATE TABLE {holdingsTable} (
                account TEXT NOT NULL, origin TEXT NOT NULL, evidence TEXT NOT NULL, external TEXT NOT NULL, game TEXT NOT NULL, status TEXT NOT NULL, path TEXT, present INTEGER NOT NULL,
                PRIMARY KEY(account,origin,evidence)
            );
            CREATE TABLE {installationsTable} (
                account TEXT NOT NULL, origin TEXT NOT NULL, evidence TEXT NOT NULL, physical TEXT NOT NULL, detail TEXT,
                PRIMARY KEY(account,origin,evidence)
            );
            CREATE INDEX {physicalIdx} ON {installationsTable}(account,physical);
            CREATE TABLE {activityTable} (
                account TEXT NOT NULL, origin TEXT NOT NULL, evidence TEXT NOT NULL, snapshot TEXT NOT NULL,
                PRIMARY KEY(account,origin,evidence)
            );
            CREATE INDEX {externalIdx} ON {holdingsTable}(account,external);
            CREATE TABLE {overridesTable} (
                account TEXT NOT NULL, game TEXT NOT NULL, field TEXT NOT NULL, value TEXT NOT NULL,
                PRIMARY KEY(account,game,field)
            );
            CREATE TABLE {sessionsTable} (
                account TEXT NOT NULL, game TEXT NOT NULL, session TEXT NOT NULL
            );
            """
        );

        var view = new RepeatableMigration(
            "observations_view",
            $"""
            DROP VIEW IF EXISTS {observationsView};
            CREATE VIEW {observationsView} AS
                SELECT h.*,o.local,o.connected,o.label,substr(o.external,1,instr(o.external,'/')-1) AS device,
                       COALESCE(json_extract(i.detail,'$.Store'),o.provider) AS provider,i.detail,
                       COALESCE(i.physical,substr(o.external,1,instr(o.external,'/')) || h.path) AS physical
                FROM {holdingsTable} h JOIN {originsTable} o ON o.account=h.account AND o.id=h.origin
                LEFT JOIN {installationsTable} i ON i.account=h.account AND i.origin=h.origin AND i.evidence=h.evidence;
            """
        );

        return (versioned, view);
    }

    public bool CanAddGames => db.Allows(Collection, AccessMode.Read | AccessMode.Write);

    public bool CanEditGame(string id) => db.Allows(Collection, AccessMode.Read | AccessMode.Write, id);

    public (string Id, string Title)? FindBySource(string provider, string externalId)
    {
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(externalId))
            return null;
        if (!db.Allows(Collection, AccessMode.Read))
            return null;
        using var connection = db.OpenScoped();
        var sql = $"""
            SELECT l.id, l.title, l.categories
            FROM {games} l
            WHERE l.account = $account
              AND (
                  EXISTS (
                      SELECT 1 FROM {sources} s
                      WHERE s.account = l.account AND s.game = l.id AND s.provider = $provider AND s.external_id = $ext
                  )
                  OR EXISTS (
                      SELECT 1 FROM {observations} o
                      WHERE o.account = l.account AND o.game = l.id AND o.provider = $provider AND o.external = $ext
                  )
              )
            ORDER BY l.id
            LIMIT 1
            """;
        using var command = Command(connection, null, sql, ("$provider", provider.Trim()), ("$ext", externalId.Trim()));
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        var entry = ReadEntry(reader);
        return db.Allows(Collection, AccessMode.Read, entry.Id) ? (entry.Id, entry.Title) : null;
    }

    public GameEntry Add(string title)
    {
        var entry = db.TransactionScoped((connection, transaction) => Insert(connection, transaction, title));
        NotifyChanged("add");
        return entry;
    }

    public GameEntry Import(GameMetadata metadata, string? target = null)
    {
        if (string.IsNullOrWhiteSpace(metadata.Provider) || string.IsNullOrWhiteSpace(metadata.ExternalId))
            throw new ArgumentException("Source metadata needs a provider and an external ID.", nameof(metadata));
        var entry = db.TransactionScoped(
            (connection, transaction) =>
            {
                var id = target ?? FindSingleBinding(connection, transaction, metadata);
                var saved = id is null
                    ? Insert(connection, transaction, metadata.Title)
                    : Get(connection, transaction, id, AccessMode.Write);
                using var save = Command(
                    connection,
                    transaction,
                    $"""
                    INSERT INTO {sources}(account,provider,external_id,game,metadata) VALUES ($account,$provider,$external,$id,$metadata)
                    ON CONFLICT(account,provider,external_id,game) DO UPDATE SET metadata=excluded.metadata
                    """,
                    ("$provider", metadata.Provider),
                    ("$external", metadata.ExternalId),
                    (GameId, saved.Id),
                    ("$metadata", JsonSerializer.Serialize(metadata))
                );
                save.ExecuteNonQuery();
                return saved;
            }
        );
        NotifyChanged("import");
        return entry;
    }

    private string? FindSingleBinding(DbConnection connection, DbTransaction transaction, GameMetadata metadata)
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write);
        using var command = Command(
            connection,
            transaction,
            $"""
            SELECT game FROM {sources} WHERE account=$account AND provider=$provider AND external_id=$external
            UNION SELECT game FROM {observations} WHERE $canRead AND account=$account AND provider=$provider AND external=$external
            """,
            ("$canRead", CanReadConnections),
            ("$provider", metadata.Provider),
            ("$external", metadata.ExternalId)
        );
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        var id = reader.GetString(0);
        if (reader.Read())
            throw new InvalidOperationException("This source describes multiple games. Choose one with --game.");
        return id;
    }

    public IReadOnlyList<GameEntry> List()
    {
        using var connection = db.OpenScoped();
        using var command = Command(
            connection,
            null,
            $"""
            SELECT id,title,categories FROM {games} WHERE account=$account
            AND ($ids IS NULL OR id IN (SELECT value FROM json_each($ids)))
            AND ($excluded IS NULL OR id NOT IN (SELECT value FROM json_each($excluded)))
            ORDER BY title,id
            """,
            ("$ids", db.ReadableChildrenJson(Collection)),
            ("$excluded", db.ExcludedChildrenJson(Collection))
        );
        using var reader = command.ExecuteReader();
        var entries = new List<GameEntry>();
        while (reader.Read())
            entries.Add(ReadEntry(reader));
        return entries;
    }

    public GameDetails Show(string id)
    {
        using var connection = db.OpenScoped();
        using var transaction = connection.BeginTransaction();
        var entry = Get(connection, transaction, id, AccessMode.Read);
        return new(
            entry,
            ReadJson<GameMetadata>(
                connection,
                transaction,
                id,
                $"SELECT metadata FROM {sources} WHERE account=$account AND game=$id ORDER BY provider,external_id"
            ),
            ReadJson<GameSession>(
                connection,
                transaction,
                id,
                $"SELECT session FROM {sessions} WHERE account=$account AND game=$id ORDER BY rowid"
            ),
            Availability(connection, transaction, id),
            ReadOverrides(connection, transaction, id)
        );
    }

    public GameEntry Edit(string id, string? title, string? addCategory, string? removeCategory)
    {
        if (title is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(title);
        var updated = db.TransactionScoped(
            (connection, transaction) =>
            {
                var entry = Get(connection, transaction, id, AccessMode.Write);
                var categories = entry.Categories.ToHashSet(StringComparer.Ordinal);
                if (addCategory is not null)
                    categories.Add(addCategory);
                if (removeCategory is not null)
                    categories.Remove(removeCategory);
                var edited = entry with
                {
                    Title = title ?? entry.Title,
                    Categories = categories.Order(StringComparer.Ordinal).ToArray(),
                };
                SaveEntry(connection, transaction, edited);
                return edited;
            }
        );
        NotifyChanged("edit");
        return updated;
    }

    private void SaveEntry(DbConnection connection, DbTransaction transaction, GameEntry edited)
    {
        using var command = Command(
            connection,
            transaction,
            $"UPDATE {games} SET title=$title,categories=$categories WHERE account=$account AND id=$id",
            (GameId, edited.Id),
            ("$title", edited.Title),
            ("$categories", JsonSerializer.Serialize(edited.Categories))
        );
        command.ExecuteNonQuery();
    }

    public void LogSession(string id, GameSession session)
    {
        if (string.IsNullOrWhiteSpace(session.Device) || session.Duration < TimeSpan.Zero)
            throw new ArgumentException("A play session needs a device and a nonnegative duration.", nameof(session));
        db.TransactionScoped(
            (connection, transaction) =>
            {
                _ = Get(connection, transaction, id, AccessMode.Write);
                using var command = Command(
                    connection,
                    transaction,
                    $"INSERT INTO {sessions}(account,game,session) VALUES ($account,$id,$session)",
                    (GameId, id),
                    ("$session", JsonSerializer.Serialize(session))
                );
                command.ExecuteNonQuery();
            }
        );
        NotifyChanged("session");
    }

    private void NotifyChanged(string action) =>
        broadcaster?.Publish(PluginProject.Id, "games.changed", new { action });

    private GameEntry Insert(DbConnection connection, DbTransaction transaction, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        db.Require(Collection, AccessMode.Read | AccessMode.Write);
        var id = Guid.NewGuid().ToString("N");
        using var command = Command(
            connection,
            transaction,
            $"INSERT INTO {games}(account,id,title) VALUES ($account,$id,$title)",
            (GameId, id),
            ("$title", title)
        );
        command.ExecuteNonQuery();
        return new(id, title, []);
    }

    private GameEntry Get(DbConnection connection, DbTransaction transaction, string id, AccessMode mode)
    {
        Require(id, AccessMode.Read | mode);
        using var command = Command(
            connection,
            transaction,
            $"SELECT id,title,categories FROM {games} WHERE account=$account AND id=$id",
            (GameId, id)
        );
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadEntry(reader) : throw new KeyNotFoundException("The game does not exist.");
    }

    private void Require(string id, AccessMode mode) => db.Require(Collection, mode, id);

    private static GameEntry ReadEntry(DbDataReader reader) =>
        new(
            reader.GetString(reader.GetOrdinal("id")),
            reader.GetString(reader.GetOrdinal("title")),
            JsonSerializer.Deserialize<string[]>(reader.GetString(reader.GetOrdinal("categories")))!
        );

    private List<T> ReadJson<T>(DbConnection connection, DbTransaction transaction, string id, string sql)
    {
        using var command = Command(connection, transaction, sql, (GameId, id));
        using var reader = command.ExecuteReader();
        var records = new List<T>();
        while (reader.Read())
            records.Add(JsonSerializer.Deserialize<T>(reader.GetString(0))!);
        return records;
    }

    private DbCommand Command(
        DbConnection connection,
        DbTransaction? transaction,
        string sql,
        params (string Name, object? Value)[] values
    )
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.AddValue("$account", db.CurrentSpace);
        foreach (var (name, value) in values)
            command.AddValue(name, value);
        return command;
    }
}
