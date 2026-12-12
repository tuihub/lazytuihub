using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed partial class GameLibrary
{
    private const string SyncColumn = "synced";
    private const string ConnectionsResource = "connections";
    private const string OriginId = "$origin";
    private const string EvidenceId = "$evidence";
    private readonly string origins;
    private readonly string holdings;
    private readonly string activity;
    private readonly string overrides;

    public bool CanReadConnections =>
        access.Allows(ResourceUri.InAccount(PluginProject.Id, access.Account, ConnectionsResource), AccessMode.Read);
    public bool CanManageConnections =>
        access.Allows(
            ResourceUri.InAccount(PluginProject.Id, access.Account, ConnectionsResource),
            AccessMode.Read | AccessMode.Write
        );

    internal void RequireOrigins(AccessMode mode) =>
        access.Require(ResourceUri.InAccount(PluginProject.Id, access.Account, ConnectionsResource), mode);

    public IReadOnlyList<GameOrigin> Origins()
    {
        RequireOrigins(AccessMode.Read);
        using var connection = database.Open();
        using var cmd = Command(
            connection,
            null,
            $"SELECT id,provider,external,label,local,connected,synced,revision FROM {origins} WHERE account=$account ORDER BY local,label"
        );
        using var rows = cmd.ExecuteReader();
        var output = new List<GameOrigin>();
        while (rows.Read())
            output.Add(
                new(
                    rows.GetString("id"),
                    rows.GetString("provider"),
                    rows.GetString("external"),
                    rows.GetString("label"),
                    rows.GetBoolean("local"),
                    rows.GetBoolean("connected"),
                    rows.IsDBNull(SyncColumn) ? null : rows.GetString(SyncColumn),
                    rows.GetInt64("revision")
                )
            );
        return output;
    }

    internal GameOrigin Connect(string provider, PlatformIdentity identity, bool local, string credential)
    {
        RequireOrigins(AccessMode.Read | AccessMode.Write);
        using var connection = database.Open();
        using var cmd = Command(
            connection,
            null,
            $"""
            INSERT INTO {origins}(account,id,provider,external,label,local,connected,credential,revision)
            VALUES ($account,$id,$provider,$external,$label,$local,1,$secret,1)
            ON CONFLICT(account,provider,external,local) DO UPDATE SET
                label=excluded.label,connected=1,credential=excluded.credential,revision=revision+1
            RETURNING id,revision,synced
            """,
            (GameId, Guid.NewGuid().ToString("N")),
            ("$provider", provider),
            ("$external", identity.Id),
            ("$label", identity.Name),
            ("$local", local),
            ("$secret", credential)
        );
        using var row = cmd.ExecuteReader();
        row.Read();
        return new(
            row.GetString("id"),
            provider,
            identity.Id,
            identity.Name,
            local,
            true,
            row.IsDBNull(SyncColumn) ? null : row.GetString(SyncColumn),
            row.GetInt64("revision")
        );
    }

    internal string Credential(GameOrigin origin)
    {
        RequireOrigins(AccessMode.Read | AccessMode.Write);
        using var connection = database.Open();
        using var cmd = Command(
            connection,
            null,
            $"SELECT credential FROM {origins} WHERE account=$account AND id=$id AND connected=1 AND revision=$revision",
            (GameId, origin.Id),
            ("$revision", origin.Revision)
        );
        return cmd.ExecuteScalar() as string
            ?? throw new InvalidOperationException("Reconnect this account before synchronizing.");
    }

    public void Disconnect(string id)
    {
        RequireOrigins(AccessMode.Write);
        using var connection = database.Open();
        using var cmd = Command(
            connection,
            null,
            $"UPDATE {origins} SET connected=0,credential=NULL,revision=revision+1 WHERE account=$account AND id=$id",
            (GameId, id)
        );
        if (cmd.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException("Connection not found.");
    }

    internal int ReplaceInventory(
        GameOrigin origin,
        IReadOnlyList<PlatformGame> rows,
        CancellationToken token,
        IReadOnlyList<ScanGap>? unreadable = null
    )
    {
        RequireOrigins(AccessMode.Read | AccessMode.Write);
        access.Require(
            ResourceUri.InAccount(PluginProject.Id, access.Account, Collection),
            AccessMode.Read | AccessMode.Write
        );
        return storage.Write(database, (connection, transaction) =>
        {
            using var stamp = Command(
                connection,
                transaction,
                $"UPDATE {origins} SET synced=$time,revision=revision+1 WHERE account=$account AND id=$id AND revision=$revision AND connected=1",
                (GameId, origin.Id),
                ("$revision", origin.Revision),
                ("$time", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture))
            );
            if (stamp.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("The connection changed during sync. Refresh and try again.");
            using var clear = Command(
                connection,
                transaction,
                $"""
                UPDATE {holdings} SET present=0 WHERE account=$account AND origin=$origin
                AND NOT EXISTS (
                    SELECT 1 FROM json_each($unreadable) gap
                    WHERE (gap.value ->> 'ExternalId' IS NULL OR {holdings}.external = gap.value ->> 'ExternalId')
                    AND ({holdings}.path = gap.value ->> 'Directory'
                        OR instr({holdings}.path, (gap.value ->> 'Directory') || $sep) = 1)
                )
                """,
                (OriginId, origin.Id),
                ("$unreadable", JsonSerializer.Serialize(unreadable ?? [])),
                ("$sep", Path.DirectorySeparatorChar.ToString())
            );
            clear.ExecuteNonQuery();
            using var clearActivity = Command(
                connection,
                transaction,
                $"DELETE FROM {activity} WHERE account=$account AND origin=$origin",
                (OriginId, origin.Id)
            );
            clearActivity.ExecuteNonQuery();
            var registered = new List<DataReference>();
            foreach (var row in rows)
            {
                token.ThrowIfCancellationRequested();
                var game = ResolveInventoryGame(connection, transaction, origin, row, registered);
                using var save = Command(
                    connection,
                    transaction,
                    $"""
                    INSERT INTO {holdings}(account,origin,evidence,external,game,status,path,present) VALUES ($account,$origin,$evidence,$external,$id,$status,$path,1)
                    ON CONFLICT(account,origin,evidence) DO UPDATE SET game=excluded.game,external=excluded.external,status=excluded.status,path=excluded.path,present=1
                    """,
                    (OriginId, origin.Id),
                    ("$external", row.Id),
                    (EvidenceId, row.Path ?? row.Id),
                    (GameId, game),
                    ("$status", row.Status),
                    ("$path", row.Path)
                );
                save.ExecuteNonQuery();
                if (row.Path is not null)
                    SaveInstallation(connection, transaction, origin.Id, row);
                if (row.Activity is { } observation)
                {
                    using var play = Command(
                        connection,
                        transaction,
                        $"INSERT INTO {activity}(account,origin,evidence,snapshot) VALUES ($account,$origin,$evidence,$snapshot)",
                        (OriginId, origin.Id),
                        (EvidenceId, row.Path ?? row.Id),
                        ("$snapshot", JsonSerializer.Serialize(observation))
                    );
                    play.ExecuteNonQuery();
                }
            }
            token.ThrowIfCancellationRequested();
            return new BusinessChange<int>(rows.Count, registered, []);
        });
    }

    private string ResolveInventoryGame(
        DbConnection connection,
        DbTransaction tx,
        GameOrigin origin,
        PlatformGame item,
        List<DataReference> registered
    )
    {
        // An explicit previous assignment survives disappearance and reappearance.
        using var prior = Command(
            connection,
            tx,
            $"SELECT game FROM {holdings} WHERE account=$account AND origin=$origin AND evidence=$evidence",
            (OriginId, origin.Id),
            (EvidenceId, item.Path ?? item.Id)
        );
        if (prior.ExecuteScalar() is string assigned)
            return assigned;
        if (item.Path is not null)
        {
            using var samePath = Command(
                connection,
                tx,
                $"SELECT game FROM {observations} WHERE account=$account AND physical=$physical ORDER BY present DESC,origin LIMIT 1",
                ("$physical", PhysicalKey(item.Path))
            );
            if (samePath.ExecuteScalar() is string existing)
                return existing;
        }
        if (item.Path is not null && item.Installation?.Store is null && origin.Provider is "discover" or "folder")
            return RegisterGame(connection, tx, item.Title, registered);
        var key = new CatalogKey(item.Installation?.Store ?? origin.Provider, item.Id);
        var match = index.Match(key);
        var gamesFound = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in match.Unique ? match.Candidates : [key])
        {
            using var find = Command(
                connection,
                tx,
                $"""
                SELECT game FROM {sources} WHERE account=$account AND provider=$provider AND external_id=$external
                UNION SELECT game FROM {observations} WHERE account=$account AND provider=$provider AND external=$external
                """,
                ("$provider", candidate.Provider),
                ("$external", candidate.Id)
            );
            using var reader = find.ExecuteReader();
            while (reader.Read())
                gamesFound.Add(reader.GetString(0));
        }
        if (gamesFound.Count == 1)
            return gamesFound.Single();
        return RegisterGame(connection, tx, item.Title, registered);
    }

    private string RegisterGame(DbConnection connection, DbTransaction tx, string title, List<DataReference> registered)
    {
        var entry = Insert(connection, tx, title);
        registered.Add(Reference(entry.Id));
        return entry.Id;
    }

    internal Dictionary<CatalogKey, string> SourceTitles(string origin)
    {
        RequireOrigins(AccessMode.Read);
        var visible = List().ToDictionary(entry => entry.Id, entry => entry.Title, StringComparer.Ordinal);
        using var db = database.Open();
        using var command = Command(
            db,
            null,
            $"SELECT provider,external,game FROM {observations} WHERE account=$account AND origin=$origin AND present=1 ORDER BY provider,external,game",
            (OriginId, origin)
        );
        using var rows = command.ExecuteReader();
        var titles = new Dictionary<CatalogKey, string>();
        while (rows.Read())
            if (visible.TryGetValue(rows.GetString("game"), out var title))
                titles.TryAdd(new(rows.GetString("provider"), rows.GetString("external")), title);
        return titles;
    }

    public void Assign(string origin, string evidence, string game) => MoveObservation(origin, evidence, game, null);

    public GameEntry Split(string origin, string evidence, string title) =>
        MoveObservation(origin, evidence, null, title);

    private GameEntry MoveObservation(string origin, string evidence, string? target, string? title)
    {
        RequireOrigins(AccessMode.Read | AccessMode.Write);
        return storage.Write(database, (db, tx) =>
        {
            using var previous = Command(
                db,
                tx,
                $"SELECT game FROM {holdings} WHERE account=$account AND origin=$origin AND evidence=$evidence",
                (OriginId, origin),
                (EvidenceId, evidence)
            );
            if (previous.ExecuteScalar() is not string from)
                throw new KeyNotFoundException("Library observation not found.");
            Require(from, AccessMode.Read | AccessMode.Write);
            var entry = target is not null ? Get(db, tx, target, AccessMode.Write) : Insert(db, tx, title!);
            using var cmd = Command(
                db,
                tx,
                $"""
                UPDATE {holdings} SET game=$id WHERE account=$account AND
                    ((origin=$origin AND evidence=$evidence) OR (origin,evidence) IN
                      (SELECT origin,evidence FROM {observations} WHERE account=$account AND physical =
                        (SELECT physical FROM {observations} WHERE account=$account AND origin=$origin AND evidence=$evidence)))
                """,
                (GameId, entry.Id),
                (OriginId, origin),
                (EvidenceId, evidence)
            );
            cmd.ExecuteNonQuery();
            return new BusinessChange<GameEntry>(entry, target is null ? [Reference(entry.Id)] : [], []);
        });
    }

    public Dictionary<string, int> OriginCounts()
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        if (!CanReadConnections)
            return counts;
        var visible = access.ReadableChildren(ResourceUri.InAccount(PluginProject.Id, access.Account, Collection));
        using var db = database.Open();
        using var cmd = Command(
            db,
            null,
            $"""
            SELECT h.origin,count(DISTINCT h.game)
            FROM {holdings} h
            JOIN {games} g ON g.account=h.account AND g.id=h.game
            WHERE h.account=$account AND h.present=1
              AND ($ids IS NULL OR g.id IN (SELECT value FROM json_each($ids)))
            GROUP BY h.origin
            """,
            ("$ids", visible is null ? null : JsonSerializer.Serialize(visible))
        );
        using var rows = cmd.ExecuteReader();
        while (rows.Read())
            counts.Add(rows.GetString(0), rows.GetInt32(1));
        return counts;
    }

    private static string PhysicalKey(string path) =>
        Environment.MachineName + "/" + (OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path);

    private void SaveInstallation(DbConnection db, DbTransaction tx, string origin, PlatformGame game)
    {
        using var cmd = Command(
            db,
            tx,
            $"""
            INSERT INTO {installations}(account,origin,evidence,physical,detail) VALUES ($account,$origin,$evidence,$physical,$detail)
            ON CONFLICT(account,origin,evidence) DO UPDATE SET physical=excluded.physical, detail=excluded.detail
            """,
            (OriginId, origin),
            (EvidenceId, game.Path),
            ("$physical", PhysicalKey(game.Path!)),
            ("$detail", game.Installation is null ? null : JsonSerializer.Serialize(game.Installation))
        );
        cmd.ExecuteNonQuery();
    }

    private readonly record struct InventorySummary(
        int Accounts,
        int Installs,
        long? Minutes,
        DateTimeOffset? LastPlayed,
        string? Icon
    );

    private Dictionary<string, InventorySummary> InventorySummaries(string? origin)
    {
        var counts = new Dictionary<string, InventorySummary>(StringComparer.Ordinal);
        if (!CanReadConnections)
            return counts;
        using var db = database.Open();
        using var cmd = Command(
            db,
            null,
            $"""
            SELECT h.game,count(DISTINCT CASE WHEN NOT h.local THEN h.origin END) AS accounts,count(DISTINCT h.physical) AS installs,
                   sum(json_extract(a.snapshot,'$.TotalMinutes')) AS minutes,
                   max(json_extract(a.snapshot,'$.LastPlayed')) AS last_played,
                   min(json_extract(a.snapshot,'$.IconUrl')) AS icon
            FROM {observations} h
            LEFT JOIN {activity} a ON a.account=h.account AND a.origin=h.origin AND a.evidence=h.evidence
            WHERE h.account=$account AND h.present=1 AND ($origin IS NULL OR h.origin=$origin) GROUP BY h.game
            """,
            (OriginId, origin)
        );
        using var rows = cmd.ExecuteReader();
        while (rows.Read())
            counts.Add(
                rows.GetString("game"),
                new(
                    rows.GetInt32("accounts"),
                    rows.GetInt32("installs"),
                    rows.IsDBNull("minutes") ? null : rows.GetInt64("minutes"),
                    rows.IsDBNull("last_played")
                        ? null
                        : DateTimeOffset.Parse(rows.GetString("last_played"), CultureInfo.InvariantCulture),
                    rows.IsDBNull("icon") ? null : rows.GetString("icon")
                )
            );
        return counts;
    }

    public IReadOnlyList<GameShelfItem> Shelf(string? origin = null)
    {
        var entries = List();
        if (origin is not null)
            RequireOrigins(AccessMode.Read);
        var counts = InventorySummaries(origin);
        using var connection = database.Open();
        var snapshots = new Dictionary<string, List<GameMetadata>>(StringComparer.Ordinal);
        using (
            var cmd = Command(
                connection,
                null,
                $"""
                SELECT game,json_remove(metadata,'$.Description','$.Publishers') FROM {sources}
                WHERE account=$account ORDER BY game,provider,external_id
                """
            )
        )
        using (var reader = cmd.ExecuteReader())
            while (reader.Read())
            {
                var id = reader.GetString(0);
                if (!snapshots.TryGetValue(id, out var list))
                    snapshots[id] = list = [];
                list.Add(JsonSerializer.Deserialize<GameMetadata>(reader.GetString(1))!);
            }
        var personal = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        using (
            var cmd = Command(
                connection,
                null,
                $"SELECT game,field,value FROM {overrides} WHERE account=$account AND field IN ('Cover','Released','Developers','Other title')"
            )
        )
        using (var reader = cmd.ExecuteReader())
            while (reader.Read())
            {
                var id = reader.GetString("game");
                if (!personal.TryGetValue(id, out var fields))
                    personal[id] = fields = new(StringComparer.Ordinal);
                fields.Add(reader.GetString("field"), reader.GetString("value"));
            }
        return entries
            .Where(entry => origin is null || counts.ContainsKey(entry.Id))
            .Select(entry =>
            {
                var count = counts.GetValueOrDefault(entry.Id);
                var records = snapshots.GetValueOrDefault(entry.Id) ?? [];
                var detail = new GameDetails(
                    entry,
                    records,
                    [],
                    [],
                    personal.GetValueOrDefault(entry.Id) ?? new(StringComparer.Ordinal)
                );
                var fields = detail.Fields.ToDictionary(f => f.Name, f => f.Value, StringComparer.Ordinal);
                var aliases = records
                    .SelectMany(r => (r.OtherTitles ?? []).Append(r.Title).Append(r.AlternativeTitle))
                    .Append(fields.GetValueOrDefault("Other title"))
                    .OfType<string>()
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                return new GameShelfItem(
                    entry.Id,
                    entry.Title,
                    count.Accounts,
                    count.Installs,
                    fields.GetValueOrDefault("Cover")
                )
                {
                    IconUrl = count.Icon,
                    TotalMinutes = count.Minutes,
                    LastPlayed = count.LastPlayed,
                    Released = fields.GetValueOrDefault("Released"),
                    Developers = fields.GetValueOrDefault("Developers"),
                    Aliases = aliases,
                    Categories = entry.Categories,
                    Providers = records.Select(r => r.Provider).Distinct(StringComparer.Ordinal).ToArray(),
                };
            })
            .ToArray();
    }

    internal IReadOnlyList<GameShelfItem> FilteredShelf(
        string query = "",
        string? category = null,
        string? provider = null,
        string scope = "All",
        string sort = "Title",
        string? connection = null
    ) => FilterShelf(Shelf(connection), query, category, provider, scope, sort).ToArray();

    private static IEnumerable<GameShelfItem> FilterShelf(
        IEnumerable<GameShelfItem> shelf,
        string query,
        string? category,
        string? provider,
        string scope,
        string sort
    )
    {
        var matches = shelf.Where(item =>
            (
                item.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                || item.Aliases.Any(alias => alias.Contains(query, StringComparison.OrdinalIgnoreCase))
            )
            && (category is null || item.Categories.Contains(category, StringComparer.Ordinal))
            && (provider is null || item.Providers.Contains(provider, StringComparer.Ordinal))
            && InScope(item, scope)
        );

        return sort switch
        {
            "Title" => matches,
            "Recently played" => matches.OrderByDescending(item => item.LastPlayed),
            "Most played" => matches.OrderByDescending(item => item.TotalMinutes),
            _ => throw new ArgumentException($"Unknown library sort '{sort}'.", nameof(sort)),
        };
    }

    private static bool InScope(GameShelfItem item, string scope) =>
        scope switch
        {
            "Installed" => item.Installations > 0,
            "Online" => item.Accounts > 0,
            "Needs match" => item.NeedsMatch,
            "All" => true,
            _ => throw new ArgumentException($"Unknown shelf scope '{scope}'.", nameof(scope)),
        };

    private List<GameAvailability> Availability(DbConnection db, DbTransaction tx, string id)
    {
        var list = new List<GameAvailability>();
        var physical = new HashSet<string>(StringComparer.Ordinal);
        if (
            !access.Allows(
                ResourceUri.InAccount(PluginProject.Id, access.Account, ConnectionsResource),
                AccessMode.Read
            )
        )
            return list;
        using var cmd = Command(
            db,
            tx,
            $"""
            SELECT h.origin AS id,h.provider,CASE WHEN h.local THEN h.device ELSE h.label END AS label,
                   h.external,h.status,h.path,h.connected,h.detail,a.snapshot,h.physical FROM {observations} h
            LEFT JOIN {activity} a ON a.account=h.account AND a.origin=h.origin AND a.evidence=h.evidence
            WHERE h.account=$account AND h.game=$id AND h.present=1 ORDER BY h.local DESC,h.connected DESC,
                   (json_extract(h.detail,'$.Store') IS NOT NULL) DESC,(json_extract(h.detail,'$.Engine') IS NOT NULL) DESC,(h.detail IS NOT NULL) DESC,h.label,h.external,h.origin
            """,
            (GameId, id)
        );
        using var rows = cmd.ExecuteReader();
        while (rows.Read())
        {
            if (!rows.IsDBNull("physical") && !physical.Add(rows.GetString("physical")))
                continue;
            list.Add(
                new(
                    rows.GetString("id"),
                    rows.GetString("provider"),
                    rows.GetString("label"),
                    rows.GetString("external"),
                    rows.GetString("status") + (rows.GetBoolean("connected") ? string.Empty : " (disconnected)"),
                    rows.IsDBNull("path") ? null : rows.GetString("path"),
                    rows.IsDBNull("snapshot")
                        ? null
                        : JsonSerializer.Deserialize<GameActivity>(rows.GetString("snapshot")),
                    rows.IsDBNull("detail")
                        ? null
                        : JsonSerializer.Deserialize<InstallationEvidence>(rows.GetString("detail"))
                )
            );
        }
        return list;
    }
}
