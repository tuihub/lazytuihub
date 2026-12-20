using System.Data.Common;
using System.Text.Json;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed partial class GameLibrary(
    PluginSqliteDatabase db,
    ResourceNode spaceNode,
    GameIdIndex index,
    IWebEventBroadcaster? broadcaster = null
) : IGameReferenceLookup
{
    private const string Collection = GamesPlugin.Group;
    private const string GameId = "$id";

    private readonly ResourceNode gamesNode = spaceNode.Child(Collection);
    private readonly ResourceNode originsNode = spaceNode.Child(ConnectionsResource);

    internal ResourceNode GamesNode => gamesNode;
    internal ResourceNode OriginsNode => originsNode;
    public string CurrentSpace => gamesNode.CurrentSpace;

    internal static (MigrationStep Versioned, RepeatableMigration View) Schema()
    {
        var versioned = MigrationStep.Sql(
            "20261213_01_games",
            """
            CREATE TABLE library (
                account TEXT NOT NULL, id TEXT NOT NULL, title TEXT NOT NULL, categories TEXT NOT NULL DEFAULT '[]',
                PRIMARY KEY(account, id)
            );
            CREATE TABLE sources (
                account TEXT NOT NULL, provider TEXT NOT NULL, external_id TEXT NOT NULL, game TEXT NOT NULL, metadata TEXT NOT NULL,
                PRIMARY KEY(account, provider, external_id, game)
            );
            CREATE TABLE connections (
                account TEXT NOT NULL, id TEXT NOT NULL, provider TEXT NOT NULL, external TEXT NOT NULL, label TEXT NOT NULL,
                local INTEGER NOT NULL, connected INTEGER NOT NULL, credential TEXT, synced TEXT, revision INTEGER NOT NULL,
                PRIMARY KEY(account,id), UNIQUE(account,provider,external,local)
            );
            CREATE TABLE inventory (
                account TEXT NOT NULL, origin TEXT NOT NULL, evidence TEXT NOT NULL, external TEXT NOT NULL, game TEXT NOT NULL, status TEXT NOT NULL, path TEXT, present INTEGER NOT NULL,
                PRIMARY KEY(account,origin,evidence)
            );
            CREATE TABLE installations (
                account TEXT NOT NULL, origin TEXT NOT NULL, evidence TEXT NOT NULL, physical TEXT NOT NULL, detail TEXT,
                PRIMARY KEY(account,origin,evidence)
            );
            CREATE INDEX idx_installations_physical ON installations(account,physical);
            CREATE TABLE activity (
                account TEXT NOT NULL, origin TEXT NOT NULL, evidence TEXT NOT NULL, snapshot TEXT NOT NULL,
                PRIMARY KEY(account,origin,evidence)
            );
            CREATE INDEX idx_inventory_external ON inventory(account,external);
            CREATE TABLE overrides (
                account TEXT NOT NULL, game TEXT NOT NULL, field TEXT NOT NULL, value TEXT NOT NULL,
                PRIMARY KEY(account,game,field)
            );
            CREATE TABLE sessions (
                account TEXT NOT NULL, game TEXT NOT NULL, session TEXT NOT NULL
            );
            """
        );

        var view = new RepeatableMigration(
            "observations_view",
            """
            DROP VIEW IF EXISTS observations;
            CREATE VIEW observations AS
                SELECT h.*,o.local,o.connected,o.label,substr(o.external,1,instr(o.external,'/')-1) AS device,
                       COALESCE(json_extract(i.detail,'$.Store'),o.provider) AS provider,i.detail,
                       COALESCE(i.physical,substr(o.external,1,instr(o.external,'/')) || h.path) AS physical
                FROM inventory h JOIN connections o ON o.account=h.account AND o.id=h.origin
                LEFT JOIN installations i ON i.account=h.account AND i.origin=h.origin AND i.evidence=h.evidence;
            """
        );

        return (versioned, view);
    }

    public bool CanAddGames => gamesNode.Allows(AccessMode.Read | AccessMode.Write);

    public bool CanEditGame(string id) => gamesNode.Child(id).Allows(AccessMode.Read | AccessMode.Write);

    public (string Id, string Title)? FindBySource(string provider, string externalId)
    {
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(externalId))
            return null;
        if (!gamesNode.Allows(AccessMode.Read))
            return null;
        using var connection = db.OpenScoped(gamesNode);
        using var command = Command(connection, null, ("$provider", provider.Trim()), ("$ext", externalId.Trim()));
        command.CommandText = """
            SELECT l.id, l.title, l.categories
            FROM library l
            WHERE l.account = $account
              AND (
                  EXISTS (
                      SELECT 1 FROM sources s
                      WHERE s.account = l.account AND s.game = l.id AND s.provider = $provider AND s.external_id = $ext
                  )
                  OR EXISTS (
                      SELECT 1 FROM observations o
                      WHERE o.account = l.account AND o.game = l.id AND o.provider = $provider AND o.external = $ext
                  )
              )
            ORDER BY l.id
            LIMIT 1
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        var entry = ReadEntry(reader);
        return gamesNode.Child(entry.Id).Allows(AccessMode.Read) ? (entry.Id, entry.Title) : null;
    }

    public GameEntry Add(string title)
    {
        var entry = db.TransactionScoped(gamesNode, (connection, transaction) =>
            Insert(connection, transaction, title)
        );
        NotifyChanged("add");
        return entry;
    }

    public GameEntry Import(GameMetadata metadata, string? target = null)
    {
        if (string.IsNullOrWhiteSpace(metadata.Provider) || string.IsNullOrWhiteSpace(metadata.ExternalId))
            throw new ArgumentException("Source metadata needs a provider and an external ID.", nameof(metadata));
        var entry = db.TransactionScoped(gamesNode, (connection, transaction) =>
        {
            var id = target ?? FindSingleBinding(connection, transaction, metadata);
            var saved = id is null
                ? Insert(connection, transaction, metadata.Title)
                : Get(connection, transaction, id, AccessMode.Write);
            using var save = Command(
                connection,
                transaction,
                ("$provider", metadata.Provider),
                ("$external", metadata.ExternalId),
                (GameId, saved.Id),
                ("$metadata", JsonSerializer.Serialize(metadata))
            );
            save.CommandText = """
                INSERT INTO sources(account,provider,external_id,game,metadata) VALUES ($account,$provider,$external,$id,$metadata)
                ON CONFLICT(account,provider,external_id,game) DO UPDATE SET metadata=excluded.metadata
                """;
            save.ExecuteNonQuery();
            return saved;
        });
        NotifyChanged("import");
        return entry;
    }

    private string? FindSingleBinding(DbConnection connection, DbTransaction transaction, GameMetadata metadata)
    {
        gamesNode.Require(AccessMode.Read | AccessMode.Write);
        using var command = Command(
            connection,
            transaction,
            ("$canRead", CanReadConnections),
            ("$provider", metadata.Provider),
            ("$external", metadata.ExternalId)
        );
        command.CommandText = """
            SELECT game FROM sources WHERE account=$account AND provider=$provider AND external_id=$external
            UNION SELECT game FROM observations WHERE $canRead AND account=$account AND provider=$provider AND external=$external
            """;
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
        using var connection = db.OpenScoped(gamesNode);
        using var command = Command(
            connection,
            null,
            ("$ids", gamesNode.ReadableChildrenJson()),
            ("$excluded", gamesNode.ExcludedChildrenJson())
        );
        command.CommandText = """
            SELECT id,title,categories FROM library WHERE account=$account
            AND ($ids IS NULL OR id IN (SELECT value FROM json_each($ids)))
            AND ($excluded IS NULL OR id NOT IN (SELECT value FROM json_each($excluded)))
            ORDER BY title,id
            """;
        using var reader = command.ExecuteReader();
        var entries = new List<GameEntry>();
        while (reader.Read())
            entries.Add(ReadEntry(reader));
        return entries;
    }

    public GameDetails Show(string id)
    {
        var gameNode = gamesNode.Child(id);
        if (!gameNode.Allows(AccessMode.Read))
            throw new KeyNotFoundException("The game does not exist.");
        using var connection = db.OpenScoped(gameNode);
        using var transaction = connection.BeginTransaction();
        var entry = ReadGame(connection, transaction, id);
        using var sourcesCommand = Command(connection, transaction, (GameId, id));
        sourcesCommand.CommandText =
            "SELECT metadata FROM sources WHERE account=$account AND game=$id ORDER BY provider,external_id";
        using var sessionsCommand = Command(connection, transaction, (GameId, id));
        sessionsCommand.CommandText = "SELECT session FROM sessions WHERE account=$account AND game=$id ORDER BY rowid";
        return new(
            entry,
            ReadJson<GameMetadata>(sourcesCommand),
            ReadJson<GameSession>(sessionsCommand),
            Availability(connection, transaction, id),
            ReadOverrides(connection, transaction, id)
        );
    }

    public GameEntry Edit(string id, string? title, string? addCategory, string? removeCategory)
    {
        if (title is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(title);
        var updated = db.TransactionScoped(gamesNode, (connection, transaction) =>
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
        });
        NotifyChanged("edit");
        return updated;
    }

    private void SaveEntry(DbConnection connection, DbTransaction transaction, GameEntry edited)
    {
        using var command = Command(
            connection,
            transaction,
            (GameId, edited.Id),
            ("$title", edited.Title),
            ("$categories", JsonSerializer.Serialize(edited.Categories))
        );
        command.CommandText =
            "UPDATE library SET title=$title,categories=$categories WHERE account=$account AND id=$id";
        command.ExecuteNonQuery();
    }

    public void LogSession(string id, GameSession session)
    {
        if (string.IsNullOrWhiteSpace(session.Device) || session.Duration < TimeSpan.Zero)
            throw new ArgumentException("A play session needs a device and a nonnegative duration.", nameof(session));
        db.TransactionScoped(gamesNode, (connection, transaction) =>
        {
            _ = Get(connection, transaction, id, AccessMode.Write);
            using var command = Command(
                connection,
                transaction,
                (GameId, id),
                ("$session", JsonSerializer.Serialize(session))
            );
            command.CommandText = "INSERT INTO sessions(account,game,session) VALUES ($account,$id,$session)";
            command.ExecuteNonQuery();
        });
        NotifyChanged("session");
    }

    private void NotifyChanged(string action) =>
        broadcaster?.Publish(PluginProject.Id, "games.changed", new { action });

    private GameEntry Insert(DbConnection connection, DbTransaction transaction, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        gamesNode.Require(AccessMode.Read | AccessMode.Write);
        var id = Guid.NewGuid().ToString("N");
        using var command = Command(connection, transaction, (GameId, id), ("$title", title));
        command.CommandText = "INSERT INTO library(account,id,title) VALUES ($account,$id,$title)";
        command.ExecuteNonQuery();
        return new(id, title, []);
    }

    private GameEntry Get(DbConnection connection, DbTransaction transaction, string id, AccessMode mode)
    {
        var gameNode = gamesNode.Child(id);
        if (mode == AccessMode.Read)
        {
            if (!gameNode.Allows(AccessMode.Read))
                throw new KeyNotFoundException("The game does not exist.");
        }
        else
        {
            gameNode.Require(AccessMode.Read | mode);
        }
        return ReadGame(connection, transaction, id);
    }

    private GameEntry ReadGame(DbConnection connection, DbTransaction transaction, string id)
    {
        using var command = Command(connection, transaction, (GameId, id));
        command.CommandText = "SELECT id,title,categories FROM library WHERE account=$account AND id=$id";
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadEntry(reader) : throw new KeyNotFoundException("The game does not exist.");
    }

    private void Require(string id, AccessMode mode) => gamesNode.Child(id).Require(mode);

    private static GameEntry ReadEntry(DbDataReader reader) =>
        new(
            reader.GetString(reader.GetOrdinal("id")),
            reader.GetString(reader.GetOrdinal("title")),
            JsonSerializer.Deserialize<string[]>(reader.GetString(reader.GetOrdinal("categories")))!
        );

    private static List<T> ReadJson<T>(DbCommand command)
    {
        using var reader = command.ExecuteReader();
        var records = new List<T>();
        while (reader.Read())
            records.Add(JsonSerializer.Deserialize<T>(reader.GetString(0))!);
        return records;
    }

    private DbCommand Command(
        DbConnection connection,
        DbTransaction? transaction,
        params (string Name, object? Value)[] values
    )
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.AddValue("$account", CurrentSpace);
        foreach (var (name, value) in values)
            command.AddValue(name, value);
        return command;
    }
}
