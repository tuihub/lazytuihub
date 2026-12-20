using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Sdk.Sqlite;

[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Migration table name is an internal constant and migration scripts are code-owned DDL/DML."
)]
[SuppressMessage(
    "Major Code Smell",
    "S2077:Formatting SQL queries is security-sensitive",
    Justification = "Migration table name is an internal constant and migration scripts are code-owned DDL/DML."
)]
public sealed class SqliteSchemaMigrator
{
    private const string DefaultTableName = "_schema_migrations";

    private readonly PluginSqliteDatabase database;
    private readonly string tableName;

    public SqliteSchemaMigrator(PluginSqliteDatabase database)
        : this(database, DefaultTableName) { }

    internal SqliteSchemaMigrator(PluginSqliteDatabase database, string tableName)
    {
        ArgumentNullException.ThrowIfNull(database);
        this.database = database;
        this.tableName = tableName;
        EnsureTable();
    }

    public bool HasAnyAppliedMigrations()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT EXISTS(SELECT 1 FROM {tableName})";
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) != 0;
    }

    public bool HasPending(IReadOnlyList<MigrationStep> steps, IReadOnlyList<RepeatableMigration>? repeatables = null)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var applied = ReadApplied();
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
        IReadOnlyList<MigrationStep> steps,
        IReadOnlyList<RepeatableMigration>? repeatables = null,
        bool backupBeforeMigrate = true
    )
    {
        ArgumentNullException.ThrowIfNull(steps);
        var orderedSteps = ValidateAndOrderSteps(steps);
        var orderedRepeatables = ValidateAndOrderRepeatables(repeatables);
        var applied = ReadApplied();
        ValidateVersionedCompatibility(orderedSteps, applied);

        var hasPending =
            orderedSteps.Any(step => !applied.ContainsKey(step.Id))
            || orderedRepeatables.Any(repeatable =>
                !applied.TryGetValue(repeatable.StorageId, out var existing)
                || !string.Equals(existing, repeatable.Checksum, StringComparison.Ordinal)
            );
        if (backupBeforeMigrate && applied.Count > 0 && hasPending)
            database.BackupTo(database.PreMigrateBackupPath);

        foreach (var step in orderedSteps)
        {
            if (applied.ContainsKey(step.Id))
                continue;
            ApplyVersionedStep(step);
        }

        foreach (var repeatable in orderedRepeatables)
        {
            if (
                applied.TryGetValue(repeatable.StorageId, out var existing)
                && string.Equals(existing, repeatable.Checksum, StringComparison.Ordinal)
            )
                continue;
            ApplyRepeatable(repeatable);
        }
    }

    private void EnsureTable()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            CREATE TABLE IF NOT EXISTS {tableName} (
                migration_id TEXT PRIMARY KEY NOT NULL,
                checksum TEXT NOT NULL,
                applied_at TEXT NOT NULL,
                duration_ms INTEGER NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    private Dictionary<string, string> ReadApplied()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT migration_id, checksum FROM {tableName}";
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

    private static void ValidateVersionedCompatibility(MigrationStep[] orderedSteps, Dictionary<string, string> applied)
    {
        var registered = orderedSteps.ToDictionary(step => step.Id, StringComparer.Ordinal);
        foreach (var (appliedId, appliedChecksum) in applied)
        {
            if (appliedId.StartsWith(MigrationStep.RepeatablePrefix, StringComparison.Ordinal))
                continue;
            if (!registered.TryGetValue(appliedId, out var step))
                throw new SchemaCompatibilityException(
                    $"Database contains applied migration '{appliedId}' which is unknown to this version (possible downgrade)."
                );
            if (!string.Equals(appliedChecksum, step.Checksum, StringComparison.Ordinal))
                throw new SchemaCompatibilityException(
                    $"Database has a checksum mismatch for applied migration '{appliedId}'."
                );
        }
    }

    private void ApplyVersionedStep(MigrationStep step) =>
        database.Transaction(
            (connection, transaction) =>
            {
                var stopwatch = Stopwatch.StartNew();
                step.Execute(connection, transaction);
                stopwatch.Stop();
                RecordMigration(connection, transaction, step.Id, step.Checksum, stopwatch.ElapsedMilliseconds);
            }
        );

    private void ApplyRepeatable(RepeatableMigration repeatable) =>
        database.Transaction(
            (connection, transaction) =>
            {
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
                    repeatable.StorageId,
                    repeatable.Checksum,
                    stopwatch.ElapsedMilliseconds
                );
            }
        );

    private void RecordMigration(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string migrationId,
        string checksum,
        long durationMs
    )
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            INSERT INTO {tableName}(migration_id, checksum, applied_at, duration_ms)
            VALUES ($id, $checksum, $appliedAt, $duration)
            ON CONFLICT(migration_id) DO UPDATE SET
                checksum = excluded.checksum,
                applied_at = excluded.applied_at,
                duration_ms = excluded.duration_ms
            """;
        command.AddValues(
            ("$id", migrationId),
            ("$checksum", checksum),
            ("$appliedAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)),
            ("$duration", durationMs)
        );
        command.ExecuteNonQuery();
    }
}
