using LazyTuiHub.Dao;

namespace LazyTuiHub.Plugins;

public static class HostMigrations
{
    public static IReadOnlyList<MigrationStep> Steps { get; } =
    [
        MigrationStep.Sql(
            "20261213_01_plugin_catalog",
            """
            CREATE TABLE IF NOT EXISTS _sys_plugin_catalog (
                id TEXT PRIMARY KEY NOT NULL,
                specification TEXT NOT NULL,
                enabled INTEGER NOT NULL,
                settings TEXT NOT NULL,
                declaration TEXT NOT NULL
            );
            """
        ),
        MigrationStep.Sql(
            "20261213_02_access",
            """
            CREATE TABLE IF NOT EXISTS _sys_access_users (
                id TEXT PRIMARY KEY,
                account TEXT NOT NULL UNIQUE,
                name TEXT NOT NULL UNIQUE,
                password_hash TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS _sys_access_devices (
                id TEXT PRIMARY KEY,
                owner TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS _sys_access_sessions (
                digest TEXT PRIMARY KEY,
                user_id TEXT NOT NULL,
                expires INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS _sys_access_grants (
                principal TEXT NOT NULL,
                uri TEXT NOT NULL,
                mode INTEGER NOT NULL,
                PRIMARY KEY (principal, uri)
            );
            """
        ),
    ];

    public static HostMigrationState Apply(SqliteDatabase database, SchemaMigrator migrator)
    {
        var hadExisting = migrator.HasAnyAppliedMigrations();
        var backupTaken = false;
        if (hadExisting && migrator.HasPending(SchemaMigrator.HostOwner, Steps))
        {
            database.BackupTo(database.PreMigrateBackupPath);
            backupTaken = true;
        }
        migrator.Migrate(SchemaMigrator.HostOwner, Steps);
        return new(hadExisting, backupTaken);
    }
}
