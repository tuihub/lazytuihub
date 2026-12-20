using LazyTuiHub.Dao;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class DaoPluginTests
{
    [Fact]
    public async Task PluginOwnedSqliteMigrationsSupportSqlCodeRepeatableBackupAndCatchUpAcrossDisable()
    {
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        var location = typeof(MigratingPluginV1).Assembly.Location;
        const string pluginId = "lazytuihub.plugin.tests.migrator";
        var v1 = new PluginSpec(pluginId, "Migrator", location, new(typeof(MigratingPluginV1).FullName!));
        var v2 = new PluginSpec(pluginId, "Migrator", location, new(typeof(MigratingPluginV2).FullName!));
        var pluginDataDir = Path.Combine(workspace.DirectoryPath, "plugin-data", pluginId);
        var pluginDbPath = Path.Combine(pluginDataDir, "data.db");
        var backupPath = Path.Combine(pluginDataDir, "data.pre-migrate.db.bak");

        await using (var run1 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [v1]))
        {
            var runtime = run1.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("active", Assert.Single(runtime.List()).Activation);
            Assert.True(File.Exists(pluginDbPath));
            Assert.False(File.Exists(backupPath));
            runtime.SetEnabled(pluginId, false);
        }

        // Host workspace.db stays strictly private and holds zero plugin tables.
        using (var hostDb = new SqliteDatabase(workspace.Database))
        using (var conn = hostDb.Open())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name IN ('items', 'summary')";
            Assert.Equal(0L, cmd.ExecuteScalar());
        }

        // Disabled during v1 -> v2 upgrade: plugin is not loaded so migrations wait until re-enabled.
        await using (var run2 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [v2]))
        {
            var runtime = run2.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("disabled", Assert.Single(runtime.List()).Activation);
            Assert.False(File.Exists(backupPath));
            runtime.SetEnabled(pluginId, true);
        }

        // Re-enabled at v2: takes plugin-local pre-migrate backup, catches up SQL + Code + changed Repeatable view.
        await using (var run3 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [v2]))
        {
            var runtime = run3.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("active", Assert.Single(runtime.List()).Activation);
            Assert.True(File.Exists(backupPath));
        }

        using (var db = new PluginSqliteDatabase(pluginDbPath))
        using (var connection = db.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT label FROM summary";
            Assert.Equal("SEED-V2", command.ExecuteScalar());
        }

        // Backup contains pre-v2 state (view still returns 'seed').
        using (var backupDb = new PluginSqliteDatabase(backupPath))
        using (var connection = backupDb.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT label FROM summary";
            Assert.Equal("seed", command.ExecuteScalar());
        }
    }

    [Fact]
    public async Task SinglePluginMigrationFailureDowngradeAndChecksumMismatchAreIsolated()
    {
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        var location = typeof(HealthySiblingPlugin).Assembly.Location;
        const string healthyId = "lazytuihub.plugin.tests.healthy";
        const string failingId = "lazytuihub.plugin.tests.failing";
        const string versionedId = "lazytuihub.plugin.tests.versioned";

        PluginSpec[] initial =
        [
            new(healthyId, "Healthy", location, new(typeof(HealthySiblingPlugin).FullName!)),
            new(failingId, "Failing", location, new(typeof(FailingMigrationPlugin).FullName!)),
            new(versionedId, "Versioned", location, new(typeof(MigratingPluginV2).FullName!)),
        ];

        await using (var app = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: initial))
        {
            var views = app
                .Services.GetRequiredService<PluginRuntime>()
                .List()
                .ToDictionary(v => v.Saved.Spec.Id, StringComparer.Ordinal);
            Assert.Equal("active", views[healthyId].Activation);
            Assert.Equal("active", views[versionedId].Activation);
            Assert.Equal("failed", views[failingId].Activation);
        }

        // Failed migration rolled back its DDL completely inside the failing plugin's own database.
        var failingDbPath = Path.Combine(workspace.DirectoryPath, "plugin-data", failingId, "data.db");
        using (var db = new PluginSqliteDatabase(failingDbPath))
        using (var connection = db.Open())
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name = 'partial'";
            Assert.Equal(0L, cmd.ExecuteScalar());
        }

        // Downgrading versionedId from V2 to V1 blocks only versionedId, while healthyId stays active.
        PluginSpec[] downgraded =
        [
            new(healthyId, "Healthy", location, new(typeof(HealthySiblingPlugin).FullName!)),
            new(versionedId, "Versioned", location, new(typeof(MigratingPluginV1).FullName!)),
        ];
        await using (var app2 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: downgraded))
        {
            var views = app2
                .Services.GetRequiredService<PluginRuntime>()
                .List()
                .ToDictionary(v => v.Saved.Spec.Id, StringComparer.Ordinal);
            Assert.Equal("active", views[healthyId].Activation);
            Assert.Equal("blocked", views[versionedId].Activation);
            Assert.Contains("downgrade", views[versionedId].Reason, StringComparison.OrdinalIgnoreCase);
        }

        // Checksum mismatch on an existing migration also blocks only that plugin.
        PluginSpec[] tampered =
        [
            new(healthyId, "Healthy", location, new(typeof(HealthySiblingPlugin).FullName!)),
            new(versionedId, "Versioned", location, new(typeof(TamperedChecksumPlugin).FullName!)),
        ];
        await using var app3 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: tampered);
        var views3 = app3
            .Services.GetRequiredService<PluginRuntime>()
            .List()
            .ToDictionary(v => v.Saved.Spec.Id, StringComparer.Ordinal);
        Assert.Equal("active", views3[healthyId].Activation);
        Assert.Equal("blocked", views3[versionedId].Activation);
        Assert.Contains("checksum", views3[versionedId].Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ToggleDataRemovalAndMetadataRemovalAreCompletelyIndependent()
    {
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        var location = typeof(FtsOwnedPlugin).Assembly.Location;
        const string pluginId = "lazytuihub.plugin.tests.orthogonal";
        var presentSpec = new PluginSpec(pluginId, "Orthogonal", location, new(typeof(FtsOwnedPlugin).FullName!));
        var dataDir = Path.Combine(workspace.DirectoryPath, "plugin-data", pluginId);

        await using (var app = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [presentSpec]))
        {
            var runtime = app.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("active", Assert.Single(runtime.List()).Activation);
            Assert.True(Directory.Exists(dataDir));
            Assert.True(File.Exists(Path.Combine(dataDir, "data.db")));
        }

        // Remove metadata first: data directory stays intact and binary is untouched.
        var missingSpec = presentSpec with { Assembly = "absent.dll" };
        await using (
            var app2 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [missingSpec])
        )
        {
            var runtime = app2.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("missing", Assert.Single(runtime.List()).Availability);
            Assert.True(runtime.RemoveMetadata(pluginId));
            Assert.False(runtime.RemoveMetadata(pluginId));
            Assert.Empty(runtime.List());
            Assert.True(Directory.Exists(dataDir));

            // Remove data even after metadata is gone and binary is missing.
            Assert.True(runtime.RemoveData(pluginId));
            Assert.False(runtime.RemoveData(pluginId));
            Assert.False(Directory.Exists(dataDir));
        }

        // Removing data does not require plugin to be disabled, and leaves catalog metadata intact.
        await using (
            var app3 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [presentSpec])
        )
        {
            var runtime = app3.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("active", Assert.Single(runtime.List()).Activation);
            Assert.True(Directory.Exists(dataDir));
            Assert.True(runtime.RemoveData(pluginId));
            Assert.False(Directory.Exists(dataDir));
            Assert.Single(runtime.List());
        }
    }

    private sealed class HealthySiblingPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration) =>
            registration.AddSqliteDatabase([
                MigrationStep.Sql("20261213_01_ok", "CREATE TABLE ok (id TEXT PRIMARY KEY);"),
            ]);
    }

    private sealed class MigratingPluginV1 : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration) =>
            registration.AddSqliteDatabase(
                [
                    MigrationStep.Sql(
                        "20261213_01_init",
                        "CREATE TABLE items (id TEXT PRIMARY KEY, name TEXT NOT NULL); INSERT INTO items(id, name) VALUES ('1', 'seed');"
                    ),
                ],
                [
                    new(
                        "summary_view",
                        "DROP VIEW IF EXISTS summary; CREATE VIEW summary AS SELECT name AS label FROM items;"
                    ),
                ]
            );
    }

    private sealed class MigratingPluginV2 : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration) =>
            registration.AddSqliteDatabase(
                [
                    MigrationStep.Sql(
                        "20261213_01_init",
                        "CREATE TABLE items (id TEXT PRIMARY KEY, name TEXT NOT NULL); INSERT INTO items(id, name) VALUES ('1', 'seed');"
                    ),
                    MigrationStep.Sql(
                        "20261213_02_col",
                        "ALTER TABLE items ADD COLUMN suffix TEXT NOT NULL DEFAULT '';"
                    ),
                    MigrationStep.Code("20261213_03_backfill", (connection, transaction) =>
                    {
                        using var cmd = connection.CreateCommand();
                        cmd.Transaction = transaction;
                        cmd.CommandText = "UPDATE items SET name = upper(name), suffix = '-V2';";
                        cmd.ExecuteNonQuery();
                    }),
                ],
                [
                    new(
                        "summary_view",
                        "DROP VIEW IF EXISTS summary; CREATE VIEW summary AS SELECT name || suffix AS label FROM items;"
                    ),
                ]
            );
    }

    private sealed class TamperedChecksumPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration) =>
            registration.AddSqliteDatabase([
                MigrationStep.Sql("20261213_01_init", "CREATE TABLE items (id TEXT PRIMARY KEY, title TEXT NOT NULL);"),
                MigrationStep.Sql("20261213_02_col", "ALTER TABLE items ADD COLUMN suffix TEXT NOT NULL DEFAULT '';"),
                MigrationStep.Code("20261213_03_backfill", (_, _) => { }),
            ]);
    }

    private sealed class FailingMigrationPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration) =>
            registration.AddSqliteDatabase([
                MigrationStep.Sql(
                    "20261213_01_broken",
                    "CREATE TABLE partial (id TEXT PRIMARY KEY); SELECT * FROM non_existent_table_xyz;"
                ),
            ]);
    }

    private sealed class FtsOwnedPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            var ftsSql = SqliteFtsIndex.CreateTableSql("items_fts");
            var db = registration.AddSqliteDatabase(
                [
                    MigrationStep.Sql(
                        "20261213_01_init",
                        $"CREATE TABLE items (id TEXT PRIMARY KEY, body TEXT NOT NULL); {ftsSql};"
                    ),
                ],
                [new("items_view", "DROP VIEW IF EXISTS items_view; CREATE VIEW items_view AS SELECT id FROM items;")]
            );
            new SqliteKvStore(db).Put("cache", "k", "v");
        }
    }
}
