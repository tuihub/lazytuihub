using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal sealed class ArticlePlugin : IApplicationPlugin
{
    private const string ReaderPageId = "reader";

    public void Configure(PluginRegistration registration)
    {
        var searchSql = SqliteFtsIndex.CreateTableSql(ArticleStore.SearchTableName);
        var db = registration.AddSqliteDatabase([
            MigrationStep.Sql(
                "20261213_01_articles",
                $"""
                CREATE TABLE articles (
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
                CREATE INDEX idx_articles_by_source ON articles(account_id, source, sequence);
                {searchSql};
                """
            ),
        ]);
        var articlesNode = registration.SpaceNode.Child(ArticleStore.CollectionName);
        registration.Services.AddSingleton(_ => new ArticleStore(db, articlesNode));
        registration.Services.AddSingleton<IArticleApi>(services => new ArticleApplication(
            services.GetRequiredService<ArticleStore>(),
            services.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),
            services.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ArticleApplication>>(),
            articlesNode,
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
                Order: 10,
                LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "阅读" }
            )
        );
        registration.ResourceLinks.Add(new(articlesNode, ReaderPageId, "/all/articles/{id}", "{id}"));
        registration.ResourceLinks.Add(new(articlesNode, ReaderPageId, "/all"));
        registration.ResourceLinks.Add(
            DeclaredResourceLink.ForPattern(
                ResourceNodeScope.Space,
                "tuihub.rss/feeds/{id}",
                ReaderPageId,
                "/feeds/{id}"
            )
        );
        registration.ResourceLinks.Add(
            DeclaredResourceLink.ForPattern(ResourceNodeScope.Space, "tuihub.rss/feeds", ReaderPageId, "")
        );
        registration.MapEndpoints = endpoints => endpoints.MapGrpcService<ArticleServiceEndpoint>();
        registration.Search = (services, query, _) =>
            ValueTask.FromResult(
                services.GetRequiredService<ArticleStore>().SearchWorkspaceHits(query.Text, query.Limit)
            );
    }
}
