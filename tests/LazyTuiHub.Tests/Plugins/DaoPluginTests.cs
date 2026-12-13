using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class DaoPluginTests
{
    [Fact]
    public async Task MigrationsSupportSqlCodeRepeatableBackupAndCatchUpAcrossDisable()
    {
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        var location = typeof(MigratingPluginV1).Assembly.Location;
        const string pluginId = "lazytuihub.plugin.tests.migrator";
        var v1 = new PluginSpec(pluginId, "Migrator", location, new(typeof(MigratingPluginV1).FullName!));
        var v2 = new PluginSpec(pluginId, "Migrator", location, new(typeof(MigratingPluginV2).FullName!));
        var backupPath = Path.Combine(workspace.DirectoryPath, "workspace.pre-migrate.db.bak");

        await using (var run1 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [v1]))
        {
            var runtime = run1.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("active", Assert.Single(runtime.List()).Activation);
            Assert.False(File.Exists(backupPath));
            var tracks = runtime.Migrator.InspectTracks();
            Assert.Contains(tracks, t => t.OwnerId == SchemaMigrator.HostOwner);
            Assert.Contains(tracks, t => t.OwnerId == pluginId && t.LatestMigrationId == "20261213_01_init");
            runtime.SetEnabled(pluginId, false);
        }

        // Disabled during v1 -> v2 upgrade: migrations wait until re-enabled.
        await using (var run2 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [v2]))
        {
            var runtime = run2.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("disabled", Assert.Single(runtime.List()).Activation);
            Assert.False(File.Exists(backupPath));
            runtime.SetEnabled(pluginId, true);
        }

        // Re-enabled at v2: takes pre-migrate backup, catches up SQL + Code + changed Repeatable view.
        await using (var run3 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [v2]))
        {
            var runtime = run3.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("active", Assert.Single(runtime.List()).Activation);
            Assert.True(File.Exists(backupPath));
            var track = runtime.Migrator.InspectTracks().Single(t => t.OwnerId == pluginId);
            Assert.Equal("20261213_03_backfill", track.LatestMigrationId);
            Assert.Equal(4, track.AppliedCount);
        }

        using (var db = new SqliteDatabase(workspace.Database))
        using (var connection = db.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT label FROM p_tests_migrator__summary";
            Assert.Equal("SEED-V2", command.ExecuteScalar());
        }

        // Backup contains pre-v2 state (no 20261213_02_col migration yet).
        using (var backupDb = new SqliteDatabase(backupPath))
        {
            var backupTrack = new SchemaMigrator(backupDb).InspectTracks().Single(t => t.OwnerId == pluginId);
            Assert.Equal("20261213_01_init", backupTrack.LatestMigrationId);
        }
    }

    [Fact]
    public async Task SinglePluginMigrationFailureDowngradeAndPrefixCollisionAreIsolated()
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
            new(
                "lazytuihub.plugin.tests.foo.bar-baz",
                "CollideA",
                location,
                new(typeof(HealthySiblingPlugin).FullName!)
            ),
            new(
                "lazytuihub.plugin.tests.foo-bar.baz",
                "CollideB",
                location,
                new(typeof(HealthySiblingPlugin).FullName!)
            ),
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
            Assert.Equal("active", views["lazytuihub.plugin.tests.foo.bar-baz"].Activation);
            Assert.Equal("blocked", views["lazytuihub.plugin.tests.foo-bar.baz"].Activation);
            Assert.Contains(
                "collides",
                views["lazytuihub.plugin.tests.foo-bar.baz"].Reason,
                StringComparison.OrdinalIgnoreCase
            );
        }

        // Failed migration rolled back its DDL completely.
        using (var db = new SqliteDatabase(workspace.Database))
        using (var connection = db.Open())
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name = 'p_tests_failing__partial'";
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
    public async Task UninstallPurgesTablesFtsViewsKvAndMigrationsEvenWhenDllIsMissing()
    {
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        var location = typeof(FtsOwnedPlugin).Assembly.Location;
        const string pluginId = "lazytuihub.plugin.tests.purgeable";
        var presentSpec = new PluginSpec(pluginId, "Purgeable", location, new(typeof(FtsOwnedPlugin).FullName!));

        await using (var app = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [presentSpec]))
        {
            var runtime = app.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("active", Assert.Single(runtime.List()).Activation);
            using var db = new SqliteDatabase(workspace.Database);
            new SqliteKvStore(db).Put(pluginId, "local", "cache", "k", "v", DateTimeOffset.UtcNow);
        }

        // Restart with DLL absent from manifest (simulating deleted DLL) and invoke uninstall.
        var missingSpec = presentSpec with { Assembly = "absent.dll" };
        await using (
            var app2 = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [missingSpec])
        )
        {
            var runtime = app2.Services.GetRequiredService<PluginRuntime>();
            Assert.Equal("missing", Assert.Single(runtime.List()).Availability);
            await runtime.InvokeHookAsync(pluginId, "uninstall", app2.Services, TestContext.Current.CancellationToken);
        }

        using var verifyDb = new SqliteDatabase(workspace.Database);
        using var connection = verifyDb.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT (SELECT COUNT(*) FROM sqlite_master WHERE name LIKE 'p_tests_purgeable__%')
                 + (SELECT COUNT(*) FROM _sys_migrations WHERE owner_id = $owner)
                 + (SELECT COUNT(*) FROM _sys_kv WHERE plugin_id = $owner)
                 + (SELECT COUNT(*) FROM _sys_retention WHERE owner = $owner)
                 + (SELECT COUNT(*) FROM _sys_receipts WHERE plugin_id = $owner)
            """;
        cmd.AddValue("$owner", pluginId);
        Assert.Equal(0L, cmd.ExecuteScalar());
    }

    private sealed class HealthySiblingPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            var table = registration.Storage.Db.Table("ok");
            registration.Migrations.Add(
                MigrationStep.Sql("20261213_01_ok", $"CREATE TABLE {table} (id TEXT PRIMARY KEY);")
            );
        }
    }

    private sealed class MigratingPluginV1 : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            var items = registration.Storage.Db.Table("items");
            var view = registration.Storage.Db.Table("summary");
            registration.Migrations.Add(
                MigrationStep.Sql(
                    "20261213_01_init",
                    $"CREATE TABLE {items} (id TEXT PRIMARY KEY, name TEXT NOT NULL); INSERT INTO {items}(id, name) VALUES ('1', 'seed');"
                )
            );
            registration.RepeatableMigrations.Add(
                new(
                    "summary_view",
                    $"DROP VIEW IF EXISTS {view}; CREATE VIEW {view} AS SELECT name AS label FROM {items};"
                )
            );
        }
    }

    private sealed class MigratingPluginV2 : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            var items = registration.Storage.Db.Table("items");
            var view = registration.Storage.Db.Table("summary");
            registration.Migrations.Add(
                MigrationStep.Sql(
                    "20261213_01_init",
                    $"CREATE TABLE {items} (id TEXT PRIMARY KEY, name TEXT NOT NULL); INSERT INTO {items}(id, name) VALUES ('1', 'seed');"
                )
            );
            registration.Migrations.Add(
                MigrationStep.Sql("20261213_02_col", $"ALTER TABLE {items} ADD COLUMN suffix TEXT NOT NULL DEFAULT '';")
            );
            registration.Migrations.Add(MigrationStep.Code("20261213_03_backfill", (connection, transaction) =>
                {
                    using var cmd = connection.CreateCommand();
                    cmd.Transaction = transaction;
                    cmd.CommandText = $"UPDATE {items} SET name = upper(name), suffix = '-V2';";
                    cmd.ExecuteNonQuery();
                }));
            registration.RepeatableMigrations.Add(
                new(
                    "summary_view",
                    $"DROP VIEW IF EXISTS {view}; CREATE VIEW {view} AS SELECT name || suffix AS label FROM {items};"
                )
            );
        }
    }

    private sealed class TamperedChecksumPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            var items = registration.Storage.Db.Table("items");
            registration.Migrations.Add(
                MigrationStep.Sql(
                    "20261213_01_init",
                    $"CREATE TABLE {items} (id TEXT PRIMARY KEY, title TEXT NOT NULL);"
                )
            );
            registration.Migrations.Add(
                MigrationStep.Sql("20261213_02_col", $"ALTER TABLE {items} ADD COLUMN suffix TEXT NOT NULL DEFAULT '';")
            );
            registration.Migrations.Add(MigrationStep.Code("20261213_03_backfill", (_, _) => { }));
        }
    }

    private sealed class FailingMigrationPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            var partial = registration.Storage.Db.Table("partial");
            registration.Migrations.Add(
                MigrationStep.Sql(
                    "20261213_01_broken",
                    $"CREATE TABLE {partial} (id TEXT PRIMARY KEY); SELECT * FROM non_existent_table_xyz;"
                )
            );
        }
    }

    private sealed class FtsOwnedPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            var items = registration.Storage.Db.Table("items");
            var view = registration.Storage.Db.Table("items_view");
            var ftsSql = SqliteFtsIndex.CreateTableSql(registration.Id, "items_fts");
            registration.Migrations.Add(
                MigrationStep.Sql(
                    "20261213_01_init",
                    $"CREATE TABLE {items} (id TEXT PRIMARY KEY, body TEXT NOT NULL); {ftsSql};"
                )
            );
            registration.RepeatableMigrations.Add(
                new("items_view", $"DROP VIEW IF EXISTS {view}; CREATE VIEW {view} AS SELECT id FROM {items};")
            );
            registration.Retentions.Add("cache");
        }
    }
}
