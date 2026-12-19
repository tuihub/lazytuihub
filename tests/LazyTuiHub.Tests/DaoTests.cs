using System.Text.Json;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Rss;
using LazyTuiHub.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class DaoTests
{
    [Fact]
    public void IdentifiersEnforceReadableAsciiPrefixesAndRejectInjection()
    {
        Assert.Equal("p_tuihub_rss__feeds", DaoIdentifiers.Table("lazytuihub.plugin.tuihub.rss", "feeds"));
        Assert.Equal(
            "i_tuihub_articles__articles__by_source",
            DaoIdentifiers.Index("lazytuihub.plugin.tuihub.articles", "articles", "by_source")
        );
        Assert.Equal("p_tests_data_dir__items", DaoIdentifiers.Table("lazytuihub.plugin.tests.data-dir", "items"));

        Assert.Throws<ArgumentException>(() => DaoIdentifiers.Table("RSS", "feeds"));
        Assert.Throws<ArgumentException>(() => DaoIdentifiers.Table("lazytuihub.plugin.tuihub.rss", "Feeds"));
        Assert.Throws<ArgumentException>(() => DaoIdentifiers.Table("lazytuihub.plugin.tuihub.rss", "1bad"));
        Assert.Throws<ArgumentException>(() => DaoIdentifiers.Table("a__b", "feeds"));
        Assert.Throws<ArgumentException>(() =>
            DaoIdentifiers.Table("lazytuihub.plugin.tuihub.rss", "x\"; DROP TABLE pipelines; --")
        );
        Assert.Throws<ArgumentException>(() => DaoIdentifiers.OwnerSlug("世界"));
        Assert.Throws<ArgumentException>(() => DaoIdentifiers.OwnerSlug("lazytuihub.plugin."));
    }

    [Fact]
    public void ScopedKvIsolatesAccountsSupportsPrefixPaginationAndExplicitExpiry()
    {
        using var workspace = new PluginWorkspace();
        using var database = new SqliteDatabase(workspace.Database);
        var access = new ResourceAccess(singleSpace: false);
        var now = new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);

        var storage = new PluginStorage(database, "lazytuihub.plugin.tests.kv", access);
        using (access.Enter(new("u1", "alice", () => [new(ResourceUri.SpaceRoot("alice"), AccessMode.All)])))
        {
            storage.UserKv.Put("items", "a/1", "one", expiresAt: now, now: now);
            storage.UserKv.Put("items", "a/2", "two", expiresAt: now.AddMinutes(5), now: now);
            storage.UserKv.Put("items", "a/3", "three", expiresAt: null, now: now);
            storage.UserKv.Put("items", "b/1", "other-prefix", expiresAt: null, now: now);

            Assert.Equal(
                ["a/2", "a/3"],
                storage.UserKv.List<string>("items", keyPrefix: "a/", now: now).Select(r => r.Key)
            );
            Assert.Equal(
                ["a/1", "a/2", "a/3"],
                storage.UserKv.List<string>("items", keyPrefix: "a/", includeExpired: true, now: now).Select(r => r.Key)
            );
            var page1 = storage.UserKv.List<string>("items", keyPrefix: "a/", limit: 1, now: now);
            Assert.Equal("a/2", Assert.Single(page1).Key);
            var page2 = storage.UserKv.List<string>(
                "items",
                keyPrefix: "a/",
                afterKey: page1[0].Key,
                limit: 1,
                now: now
            );
            Assert.Equal("a/3", Assert.Single(page2).Key);

            Assert.True(storage.UserKv.Keep("items", "a/2"));
            Assert.False(storage.UserKv.Keep("items", "missing"));
            Assert.Null(storage.UserKv.Get<string>("items", "a/2", now: now.AddHours(1))!.ExpiresAt);
            Assert.True(storage.UserKv.Delete("items", "b/1"));
            Assert.Null(storage.UserKv.Get<string>("items", "b/1", now: now));
        }

        using (access.Enter(new("u2", "bob", () => [new(ResourceUri.SpaceRoot("bob"), AccessMode.All)])))
        {
            Assert.Empty(storage.UserKv.List<string>("items", includeExpired: true, now: now));
            storage.UserKv.Put("items", "a/2", "bob-value", now: now);
            Assert.Equal("bob-value", storage.UserKv.Get<string>("items", "a/2", now: now)!.Value);
        }

        storage.PluginKv.Put("global_cache", "k1", new { count = 7 }, expiresAt: now, now: now);
        storage.PluginKv.Put("global_cache", "k2", new { count = 9 }, expiresAt: null, now: now);
        Assert.Single(storage.PluginKv.List<JsonElement>("global_cache", now: now));
        Assert.Equal(2, storage.PluginKv.List<JsonElement>("global_cache", includeExpired: true, now: now).Count);

        var kv = new SqliteKvStore(database);
        Assert.Equal(1, kv.DeleteExpired("lazytuihub.plugin.tests.kv", "items", now.AddHours(1)));
        Assert.Equal(1, kv.DeleteExpired("lazytuihub.plugin.tests.kv", "global_cache", now.AddHours(1)));
        Assert.Single(storage.PluginKv.List<JsonElement>("global_cache", includeExpired: true, now: now));
    }

    [Fact]
    public void RssDetailsUseExplicitRetentionAndCanBePromotedBeforeDeletion()
    {
        using var workspace = new PluginWorkspace();
        using var database = new SqliteDatabase(workspace.Database);
        var now = new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
        var clock = new ManualClock(now);
        var storage = new PluginStorage(database, "lazytuihub.plugin.tuihub.rss", new(singleSpace: true));
        var details = new RssDetails(storage.UserKv, TimeSpan.FromMinutes(1), clock);
        details.Capture(
            new LazyTuiHub.Nodes.HttpDocument(new("https://example.com/feed"), [1, 2, 3], new("rss.feed", "example"))
        );
        var saved = Assert.Single(details.Read());
        Assert.Equal(now.AddMinutes(1), saved.ExpiresAt);
        Assert.Equal(3L, saved.Value.Bytes);
        clock.Now = now.AddMinutes(1);
        Assert.Empty(details.Read());
        Assert.Single(details.Read(includeExpired: true));
        Assert.True(details.Keep(saved.Key));
        Assert.Null(Assert.Single(details.Read()).ExpiresAt);
    }

    [Fact]
    public void FtsIndexAndReceiptsShareTransactionRollbackAndIsolateAccounts()
    {
        using var workspace = new PluginWorkspace();
        using var database = new SqliteDatabase(workspace.Database);
        Assert.True(SqliteFtsIndex.IsAvailable(database));
        Assert.True(SqliteFtsIndex.IsAvailable(database));

        var migrator = new SchemaMigrator(database);
        migrator.Migrate(
            "lazytuihub.plugin.tests.fts",
            [
                MigrationStep.Sql(
                    "20261213_01_init",
                    SqliteFtsIndex.CreateTableSql("lazytuihub.plugin.tests.fts", "search")
                ),
            ]
        );
        var access = new ResourceAccess(singleSpace: false);
        var db = new PluginDb(database, "lazytuihub.plugin.tests.fts", access);
        var fts = db.Fts("search");

        using (access.Enter(new("u1", "alice", () => [new(ResourceUri.SpaceRoot("alice"), AccessMode.All)])))
        {
            Assert.Throws<InvalidOperationException>(() =>
                db.Transaction("docs", AccessMode.Write, (connection, transaction) =>
                {
                    fts.Index(connection, transaction, db.CurrentSpace, "ghost", "rollback searchable");
                    db.WriteReceipt(connection, transaction, "docs.create", "req-1", "ghost", "hash-a");
                    throw new InvalidOperationException("Abort transaction.");
                })
            );
            Assert.Empty(fts.Search("searchable", db.CurrentSpace));

            db.Transaction("docs", AccessMode.Write, (connection, transaction) =>
            {
                Assert.Null(db.TryReadReceipt(connection, transaction, "docs.create", "req-1"));
                fts.Index(connection, transaction, db.CurrentSpace, "present", "committed searchable");
                db.WriteReceipt(connection, transaction, "docs.create", "req-1", "present", "hash-a");
            });
            Assert.Equal("present", Assert.Single(fts.Search("searchable", db.CurrentSpace)));

            var receipt = db.Transaction("docs", AccessMode.Read, (connection, transaction) =>
                db.TryReadReceipt(connection, transaction, "docs.create", "req-1")
            );
            Assert.NotNull(receipt);
            Assert.Equal("present", receipt.ResourceId);
            Assert.Equal("hash-a", receipt.PayloadHash);
        }

        using (access.Enter(new("u2", "bob", () => [new(ResourceUri.SpaceRoot("bob"), AccessMode.All)])))
        {
            Assert.Empty(fts.Search("searchable", db.CurrentSpace));
        }
    }

    [Fact]
    public async Task RetentionOnlyTouchesRegisteredCollectionsAndContinuesWhileOwnerDisabled()
    {
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        var now = new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
        const string rssId = "lazytuihub.plugin.tuihub.rss";
        const string registered = "fetch_details";
        const string unregistered = "private_details";

        await using (var app = PluginTestHost.Create(workspace.Database, http))
        {
            var runtime = app.Services.GetRequiredService<PluginRuntime>();
            using var db = new SqliteDatabase(workspace.Database);
            var kv = new SqliteKvStore(db);
            kv.Put(rssId, "local", unregistered, "keep-private", true, now, now);
            kv.Put(rssId, "local", registered, "expired", true, now, now);
            kv.Put(rssId, "local", registered, "keep", true, now, null);

            runtime.Retention.SetEnabled(rssId, registered, false);
            runtime.Retention.Clean(now, TestContext.Current.CancellationToken);
            Assert.Equal(2, kv.List<bool>(rssId, "local", registered, now, includeExpired: true).Count);
        }

        await using var restarted = PluginTestHost.Create(workspace.Database, http);
        var manager = restarted.Services.GetRequiredService<PluginRuntime>();
        Assert.Equal("paused", Assert.Single(manager.Retention.List()).State);
        manager.Retention.SetEnabled(rssId, registered, true);
        var result = Assert.Single(manager.Retention.Clean(now, TestContext.Current.CancellationToken));
        Assert.Equal(1, result.Saved.LastDeleted);
        Assert.Null(result.Saved.LastError);

        using (var db = new SqliteDatabase(workspace.Database))
        {
            var kv = new SqliteKvStore(db);
            Assert.Single(kv.List<bool>(rssId, "local", registered, now, includeExpired: true));
            Assert.Single(kv.List<bool>(rssId, "local", unregistered, now, includeExpired: true));
            kv.Put(rssId, "local", registered, "expires-while-disabled", true, now, now);
        }

        manager.SetEnabled(rssId, false);
        await using var disabled = PluginTestHost.Create(workspace.Database, http);
        var inactiveOwner = disabled.Services.GetRequiredService<PluginRuntime>();
        Assert.Equal("disabled", inactiveOwner.List().Single(view => view.Saved.Spec.Id == rssId).Activation);
        Assert.Equal(
            1,
            Assert.Single(inactiveOwner.Retention.Clean(now, TestContext.Current.CancellationToken)).Saved.LastDeleted
        );

        using var verifyDb = new SqliteDatabase(workspace.Database);
        Assert.Single(new SqliteKvStore(verifyDb).List<bool>(rssId, "local", registered, now, includeExpired: true));
    }

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
