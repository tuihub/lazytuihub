using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;

namespace LazyTuiHub.Dao;

public sealed class SchemaMigrator(SqliteDatabase database)
{
    private readonly SqliteSchemaMigrator inner = new(database.Inner, "_sys_migrations");

    public bool HasAnyAppliedMigrations() => inner.HasAnyAppliedMigrations();

    public bool HasPending(
        IReadOnlyList<MigrationStep> steps,
        IReadOnlyList<RepeatableMigration>? repeatables = null
    ) => inner.HasPending(steps, repeatables);

    public void Migrate(
        IReadOnlyList<MigrationStep> steps,
        IReadOnlyList<RepeatableMigration>? repeatables = null,
        bool backupBeforeMigrate = true
    ) => inner.Migrate(steps, repeatables, backupBeforeMigrate);
}
