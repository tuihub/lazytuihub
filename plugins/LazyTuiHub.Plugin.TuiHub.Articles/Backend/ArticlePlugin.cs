using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal sealed class ArticlePlugin : IApplicationPlugin
{
    private const string ReaderPageId = "reader";

    public void Configure(PluginRegistration registration)
    {
        var db = registration.Storage.Db;
        var articlesTable = db.Table(ArticleStore.CollectionName);
        var bySourceIndex = db.Index(ArticleStore.CollectionName, "by_source");
        var searchSql = SqliteFtsIndex.CreateTableSql(PluginProject.Id, ArticleStore.SearchTableName);
        registration.Migrations.Add(
            MigrationStep.Sql(
                "20261213_01_articles",
                $"""
                CREATE TABLE {articlesTable} (
                    sequence INTEGER PRIMARY KEY,
                    id TEXT UNIQUE NOT NULL,
                    account_id TEXT NOT NULL,
                    source TEXT NOT NULL,
                    entry_id TEXT NOT NULL,
                    title TEXT NOT NULL,
                    url TEXT NOT NULL,
                    content TEXT NOT NULL,
                    published_at TEXT,
                    is_read INTEGER NOT NULL DEFAULT 0,
                    UNIQUE(account_id, source, entry_id)
                );
                CREATE INDEX {bySourceIndex} ON {articlesTable}(account_id, source, sequence);
                {searchSql};
                """
            )
        );
        registration.Services.AddSingleton(_ => new ArticleStore(db));
        registration.Services.AddSingleton<IArticleApi>(services => new ArticleApplication(
            services.GetRequiredService<ArticleStore>(),
            services.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),
            services.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ArticleApplication>>(),
            services.GetRequiredService<ResourceAccess>(),
            services.GetService<IWebEventBroadcaster>()
        ));
        registration.DataTypes.Add("articles.article");
        registration.RegisterNodes = (nodes, services) =>
            ArticleModule.Register(
                nodes,
                services.GetRequiredService<ArticleStore>(),
                services.GetService<IWebEventBroadcaster>()
            );
        registration.AddCapabilities<LocalArticleOperations>("articles");
        registration.Pages.Add(
            new(
                ReaderPageId,
                "Reader",
                "book",
                new(PluginProject.Id, ArticleStore.CollectionName, AccessMode.Read),
                Order: 10,
                LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "阅读" }
            )
        );
        var articlesKey = ResourceUri.PluginKey(PluginProject.Id);
        registration.ResourceLinks.Add(new(articlesKey, "articles/{id}", ReaderPageId, "/all/articles/{id}"));
        registration.ResourceLinks.Add(new(articlesKey, "articles", ReaderPageId, "/all"));
        registration.ResourceLinks.Add(new("tuihub.rss", "feeds/{id}", ReaderPageId, "/feeds/{id}"));
        registration.ResourceLinks.Add(new("tuihub.rss", "feeds", ReaderPageId, ""));
        registration.MapEndpoints = endpoints => endpoints.MapGrpcService<ArticleServiceEndpoint>();
        registration.Search = (services, query, _) =>
            ValueTask.FromResult(
                services.GetRequiredService<ArticleStore>().SearchWorkspaceHits(query.Text, query.Limit)
            );
    }
}
