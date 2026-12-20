using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Rss;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class DaoTests
{
    [Fact]
    public void SqliteStorageHelperValidatesDatabasePathsAndRejectsForeignBackends()
    {
        using var workspace = new PluginWorkspace();
        var dataDir = Path.Combine(workspace.DirectoryPath, "plugin-data", "lazytuihub.plugin.tests.paths");
        ISqlitePluginStorage sqlite = new SqlitePluginStorage(dataDir);

        Assert.Equal(PluginStorageKind.Sqlite, sqlite.Kind);
        Assert.Equal(Path.Combine(Path.GetFullPath(dataDir), "data.db"), sqlite.DatabasePath());
        Assert.Equal(Path.Combine(Path.GetFullPath(dataDir), "cache.db"), sqlite.DatabasePath("cache.db"));

        Assert.Throws<ArgumentException>(() => sqlite.DatabasePath(""));
        Assert.Throws<ArgumentException>(() => sqlite.DatabasePath(".."));
        Assert.Throws<ArgumentException>(() => sqlite.DatabasePath("../escape.db"));
        Assert.Throws<ArgumentException>(() => sqlite.DatabasePath("sub/nested.db"));
        Assert.Throws<ArgumentException>(() => sqlite.DatabasePath(Path.Combine(workspace.DirectoryPath, "abs.db")));

        IPluginStorage postgres = new StubPostgreSqlStorage("Host=localhost", "p_tests_pg");
        Assert.Equal(PluginStorageKind.PostgreSql, postgres.Kind);
        Assert.Throws<NotSupportedException>(() => postgres.RequireSqlite());
        Assert.Throws<NotSupportedException>(() => postgres.OpenDatabase());
    }

    [Fact]
    public void SqliteKvStoreIsolatesSpacesSupportsPrefixPaginationExpiryAndTransactions()
    {
        using var workspace = new PluginWorkspace();
        var dataDir = Path.Combine(workspace.DirectoryPath, "plugin-data", "lazytuihub.plugin.tests.kv");
        using var db = new SqlitePluginStorage(dataDir).OpenDatabase();
        var resourceAccess = new ResourceAccess(singleSpace: false);
        var rootNode = ResourceNode.CreateSpacePluginRoot("lazytuihub.plugin.tests.kv", resourceAccess);
        var kv = new SqliteKvStore(db);
        var userKv = kv.Scoped(rootNode);
        var now = new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);

        using (resourceAccess.Enter(new("u1", "alice", () => [new(ResourceUri.SpaceRoot("alice"), AccessMode.All)])))
        {
            userKv.Put("items", "a/1", "one", expiresAt: now, now: now);
            userKv.Put("items", "a/2", "two", expiresAt: now.AddMinutes(5), now: now);
            userKv.Put("items", "a/3", "three", expiresAt: null, now: now);
            userKv.Put("items", "b/1", "other-prefix", expiresAt: null, now: now);

            Assert.Equal(["a/2", "a/3"], userKv.List<string>("items", keyPrefix: "a/", now: now).Select(r => r.Key));
            Assert.Equal(
                ["a/1", "a/2", "a/3"],
                userKv.List<string>("items", keyPrefix: "a/", includeExpired: true, now: now).Select(r => r.Key)
            );
            var page1 = userKv.List<string>("items", keyPrefix: "a/", limit: 1, now: now);
            Assert.Equal("a/2", Assert.Single(page1).Key);
            var page2 = userKv.List<string>("items", keyPrefix: "a/", afterKey: page1[0].Key, limit: 1, now: now);
            Assert.Equal("a/3", Assert.Single(page2).Key);

            Assert.True(userKv.Keep("items", "a/2"));
            Assert.False(userKv.Keep("items", "missing"));
            Assert.Null(userKv.Get<string>("items", "a/2", now: now.AddHours(1))!.ExpiresAt);
            Assert.True(userKv.Delete("items", "b/1"));
            Assert.Null(userKv.Get<string>("items", "b/1", now: now));
        }

        using (resourceAccess.Enter(new("u2", "bob", () => [new(ResourceUri.SpaceRoot("bob"), AccessMode.All)])))
        {
            Assert.Empty(userKv.List<string>("items", includeExpired: true, now: now));
            userKv.Put("items", "a/2", "bob-value", now: now);
            Assert.Equal("bob-value", userKv.Get<string>("items", "a/2", now: now)!.Value);
        }

        kv.Put("global_cache", "k1", new { count = 7 }, expiresAt: now, now: now);
        kv.Put("global_cache", "k2", new { count = 9 }, expiresAt: null, now: now);
        Assert.Single(kv.List<JsonElement>("global_cache", now: now));
        Assert.Equal(2, kv.List<JsonElement>("global_cache", includeExpired: true, now: now).Count);

        Assert.Throws<InvalidOperationException>(() =>
            db.Transaction(
                (conn, tx) =>
                {
                    kv.Put(conn, tx, "global_cache", "rolled-back", new { count = 99 }, now: now);
                    throw new InvalidOperationException("Abort");
                }
            )
        );
        Assert.Null(kv.Get<JsonElement>("global_cache", "rolled-back", now: now));

        Assert.Equal(1, kv.DeleteExpired("items", now.AddHours(1)));
        Assert.Equal(1, kv.DeleteExpired("global_cache", now.AddHours(1)));
        Assert.Single(kv.List<JsonElement>("global_cache", includeExpired: true, now: now));
    }

    [Fact]
    public void RssDetailsExpireCanBePromotedAndPruneLazily()
    {
        using var workspace = new PluginWorkspace();
        var dataDir = Path.Combine(workspace.DirectoryPath, "plugin-data", "lazytuihub.plugin.tuihub.rss");
        using var db = new SqlitePluginStorage(dataDir).OpenDatabase();
        var now = new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
        var clock = new ManualClock(now);
        var rssRoot = ResourceNode.CreateSpacePluginRoot(
            "lazytuihub.plugin.tuihub.rss",
            new ResourceAccess(singleSpace: true)
        );
        var details = new RssDetails(new SqliteKvStore(db).Scoped(rssRoot), TimeSpan.FromMinutes(1), clock);

        details.Capture(new HttpDocument(new("https://example.com/feed"), [1, 2, 3], new("rss.feed", "example")));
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
    public void FtsIndexSharesTransactionRollbackAndIsolatesSpaces()
    {
        using var workspace = new PluginWorkspace();
        var dataDir = Path.Combine(workspace.DirectoryPath, "plugin-data", "lazytuihub.plugin.tests.fts");
        using var db = new SqlitePluginStorage(dataDir).OpenDatabase();
        Assert.True(SqliteFtsIndex.IsAvailable(db));

        db.Migrate([MigrationStep.Sql("20261213_01_init", SqliteFtsIndex.CreateTableSql("search"))]);
        var resourceAccess = new ResourceAccess(singleSpace: false);
        var docs = ResourceNode.CreateSpacePluginRoot("lazytuihub.plugin.tests.fts", resourceAccess).Child("docs");
        var fts = new SqliteFtsIndex(db, "search");

        using (resourceAccess.Enter(new("u1", "alice", () => [new(ResourceUri.SpaceRoot("alice"), AccessMode.All)])))
        {
            Assert.Throws<InvalidOperationException>(() =>
                db.Transaction(docs, AccessMode.Write, (connection, transaction) =>
                {
                    fts.Index(connection, transaction, docs.CurrentSpace, "ghost", "rollback searchable");
                    throw new InvalidOperationException("Abort transaction.");
                })
            );
            Assert.Empty(fts.Search("searchable", docs.CurrentSpace));

            db.Transaction(docs, AccessMode.Write, (connection, transaction) =>
                fts.Index(connection, transaction, docs.CurrentSpace, "present", "committed searchable")
            );
            Assert.Equal("present", Assert.Single(fts.Search("searchable", docs.CurrentSpace)));
        }

        using (resourceAccess.Enter(new("u2", "bob", () => [new(ResourceUri.SpaceRoot("bob"), AccessMode.All)])))
        {
            Assert.Empty(fts.Search("searchable", docs.CurrentSpace));
        }
    }

    private sealed class StubPostgreSqlStorage(string connectionString, string schema) : IPostgreSqlPluginStorage
    {
        public PluginStorageKind Kind => PluginStorageKind.PostgreSql;
        public string ConnectionString => connectionString;
        public string Schema => schema;
    }

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
