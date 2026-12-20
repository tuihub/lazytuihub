using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using LazyTuiHub.Sdk;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Dao;

[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Migration scripts are trusted code-owned DDL/DML and purge targets come from validated plugin prefixes in sqlite_master."
)]
[SuppressMessage(
    "Major Code Smell",
    "S2077:Formatting SQL queries is security-sensitive",
    Justification = "Repeatable SQL is code-owned DDL and dropped identifiers are double-quoted names read from sqlite_master."
)]
public sealed class SchemaMigrator(SqliteDatabase database)
{
    public const string HostOwner = "host";
    private const string OwnerParam = "$owner";

    public bool HasAnyAppliedMigrations()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM _sys_migrations)";
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) != 0;
    }

    public bool HasPending(
        string ownerId,
        IReadOnlyList<MigrationStep> steps,
        IReadOnlyList<RepeatableMigration>? repeatables = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        var applied = ReadApplied(ownerId);
        if (steps.Any(step => !applied.ContainsKey(step.Id)))
            return true;
        if (repeatables is null)
            return false;
        return repeatables.Any(repeatable =>
            !applied.TryGetValue(repeatable.StorageId, out var existing)
            || !string.Equals(existing, repeatable.Checksum, StringComparison.Ordinal)
        );
    }

    public void Migrate(
        string ownerId,
        IReadOnlyList<MigrationStep> steps,
        IReadOnlyList<RepeatableMigration>? repeatables = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        var orderedSteps = ValidateAndOrderSteps(steps);
        var orderedRepeatables = ValidateAndOrderRepeatables(repeatables);
        var applied = ReadApplied(ownerId);
        ValidateVersionedCompatibility(ownerId, orderedSteps, applied);

        foreach (var step in orderedSteps)
        {
            if (applied.ContainsKey(step.Id))
                continue;
            ApplyVersionedStep(ownerId, step);
        }

        foreach (var repeatable in orderedRepeatables)
        {
            if (
                applied.TryGetValue(repeatable.StorageId, out var existing)
                && string.Equals(existing, repeatable.Checksum, StringComparison.Ordinal)
            )
                continue;
            ApplyRepeatable(ownerId, repeatable);
        }
    }

    public IReadOnlyList<MigrationTrackSummary> InspectTracks()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT owner_id,
                   COUNT(*) AS applied_count,
                   COALESCE(
                       MAX(CASE WHEN substr(migration_id, 1, 3) <> 'R__' THEN migration_id END),
                       MAX(migration_id),
                       ''
                   ) AS latest_migration_id,
                   MAX(applied_at) AS last_applied_at
            FROM _sys_migrations
            GROUP BY owner_id
            ORDER BY owner_id
            """;
        using var reader = command.ExecuteReader();
        var tracks = new List<MigrationTrackSummary>();
        while (reader.Read())
        {
            tracks.Add(
                new(
                    reader.GetString(reader.GetOrdinal("owner_id")),
                    reader.GetInt32(reader.GetOrdinal("applied_count")),
                    reader.GetString(reader.GetOrdinal("latest_migration_id")),
                    reader.ReadUtcOrNull("last_applied_at")
                )
            );
        }
        return tracks;
    }

    public int PurgeOwner(string ownerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        if (string.Equals(ownerId, HostOwner, StringComparison.Ordinal))
            throw new ArgumentException("The host migration track cannot be purged.", nameof(ownerId));

        var prefix = DaoIdentifiers.TablePrefix(ownerId);
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var dropped = 0;

        foreach (var view in FindOwnedObjects(connection, transaction, "view", prefix, virtualOnly: false))
        {
            ExecuteDrop(connection, transaction, "VIEW", view);
            dropped++;
        }
        foreach (var virtualTable in FindOwnedObjects(connection, transaction, "table", prefix, virtualOnly: true))
        {
            ExecuteDrop(connection, transaction, "TABLE", virtualTable);
            dropped++;
        }
        foreach (var table in FindOwnedObjects(connection, transaction, "table", prefix, virtualOnly: false))
        {
            ExecuteDrop(connection, transaction, "TABLE", table);
            dropped++;
        }

        DeleteOwnerMetadata(connection, transaction, ownerId);
        transaction.Commit();
        return dropped;
    }

    private Dictionary<string, string> ReadApplied(string ownerId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT migration_id, checksum FROM _sys_migrations WHERE owner_id = $owner";
        command.AddValue(OwnerParam, ownerId);
        using var reader = command.ExecuteReader();
        var applied = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.Read())
            applied.Add(reader.GetString(0), reader.GetString(1));
        return applied;
    }

    private static MigrationStep[] ValidateAndOrderSteps(IReadOnlyList<MigrationStep> steps)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (steps.FirstOrDefault(step => !seen.Add(step.Id)) is { } duplicate)
            throw new ArgumentException($"Duplicate migration ID '{duplicate.Id}'.", nameof(steps));
        return steps.OrderBy(step => step.Id, StringComparer.Ordinal).ToArray();
    }

    private static RepeatableMigration[] ValidateAndOrderRepeatables(IReadOnlyList<RepeatableMigration>? repeatables)
    {
        if (repeatables is null || repeatables.Count == 0)
            return [];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (repeatables.FirstOrDefault(repeatable => !seen.Add(repeatable.Id)) is { } duplicate)
            throw new ArgumentException($"Duplicate repeatable migration ID '{duplicate.Id}'.", nameof(repeatables));
        return repeatables.OrderBy(repeatable => repeatable.Id, StringComparer.Ordinal).ToArray();
    }

    private static void ValidateVersionedCompatibility(
        string ownerId,
        MigrationStep[] orderedSteps,
        Dictionary<string, string> applied
    )
    {
        var registered = orderedSteps.ToDictionary(step => step.Id, StringComparer.Ordinal);
        foreach (var (appliedId, appliedChecksum) in applied)
        {
            if (appliedId.StartsWith(MigrationStep.RepeatablePrefix, StringComparison.Ordinal))
                continue;
            if (!registered.TryGetValue(appliedId, out var step))
                throw new SchemaCompatibilityException(
                    $"Schema track '{ownerId}' contains applied migration '{appliedId}' which is unknown to this version (possible downgrade)."
                );
            if (!string.Equals(appliedChecksum, step.Checksum, StringComparison.Ordinal))
                throw new SchemaCompatibilityException(
                    $"Schema track '{ownerId}' has a checksum mismatch for applied migration '{appliedId}'."
                );
        }
    }

    private void ApplyVersionedStep(string ownerId, MigrationStep step)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var stopwatch = Stopwatch.StartNew();
        step.Execute(connection, transaction);
        stopwatch.Stop();
        RecordMigration(connection, transaction, ownerId, step.Id, step.Checksum, stopwatch.ElapsedMilliseconds);
        transaction.Commit();
    }

    private void ApplyRepeatable(string ownerId, RepeatableMigration repeatable)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var stopwatch = Stopwatch.StartNew();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = repeatable.Sql;
            command.ExecuteNonQuery();
        }
        stopwatch.Stop();
        RecordMigration(
            connection,
            transaction,
            ownerId,
            repeatable.StorageId,
            repeatable.Checksum,
            stopwatch.ElapsedMilliseconds
        );
        transaction.Commit();
    }

    private static void RecordMigration(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string ownerId,
        string migrationId,
        string checksum,
        long durationMs
    )
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO _sys_migrations(owner_id, migration_id, checksum, applied_at, duration_ms)
            VALUES ($owner, $id, $checksum, $appliedAt, $duration)
            ON CONFLICT(owner_id, migration_id) DO UPDATE SET
                checksum = excluded.checksum,
                applied_at = excluded.applied_at,
                duration_ms = excluded.duration_ms
            """;
        command.AddValue(OwnerParam, ownerId);
        command.AddValue("$id", migrationId);
        command.AddValue("$checksum", checksum);
        command.AddValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        command.AddValue("$duration", durationMs);
        command.ExecuteNonQuery();
    }

    private static List<string> FindOwnedObjects(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string type,
        string prefix,
        bool virtualOnly
    )
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = virtualOnly
            ? """
                SELECT name FROM sqlite_master
                WHERE type = $type
                  AND substr(name, 1, length($prefix)) = $prefix
                  AND sql LIKE 'CREATE VIRTUAL TABLE%'
                ORDER BY name
                """
            : """
                SELECT name FROM sqlite_master
                WHERE type = $type
                  AND substr(name, 1, length($prefix)) = $prefix
                ORDER BY name
                """;
        command.AddValue("$type", type);
        command.AddValue("$prefix", prefix);
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
            names.Add(reader.GetString(0));
        return names;
    }

    private static void ExecuteDrop(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string kind,
        string name
    )
    {
        var quoted = name.Replace("\"", "\"\"", StringComparison.Ordinal);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"DROP {kind} IF EXISTS \"{quoted}\"";
        command.ExecuteNonQuery();
    }

    private static void DeleteOwnerMetadata(SqliteConnection connection, SqliteTransaction transaction, string ownerId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM _sys_kv WHERE plugin_id = $owner;
            DELETE FROM _sys_receipts WHERE plugin_id = $owner;
            DELETE FROM _sys_retention WHERE owner = $owner;
            DELETE FROM _sys_migrations WHERE owner_id = $owner;
            """;
        command.AddValue(OwnerParam, ownerId);
        command.ExecuteNonQuery();
    }
}
