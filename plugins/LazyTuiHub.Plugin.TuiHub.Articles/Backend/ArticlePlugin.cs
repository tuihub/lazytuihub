using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal sealed class ArticlePlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        registration.Daos.Requirements.Add(new("database", DaoMode.Native, DaoContracts.Relational, Backend: "sqlite"));
        registration.Daos.Requirements.Add(
            new("search", DaoMode.BackendSpecific, DaoContracts.SqliteSearch, Backend: "sqlite")
        );
        registration.Services.AddSingleton(services => new ArticleStore(
            registration.Daos,
            registration.Storage,
            services.GetRequiredService<ResourceAccess>()
        ));
        registration.Services.AddSingleton<IArticleApi, ArticleApplication>();
        registration.DataTypes.Add("articles.article");
        registration.RegisterNodes = (nodes, services) =>
            ArticleModule.Register(nodes, services.GetRequiredService<ArticleStore>());
        foreach (var workflow in ArticleModule.Pipelines())
            registration.Workflows.Add(workflow);
        registration.AddCapabilities<LocalArticleOperations>("articles");
        registration.Services.AddTransient<ArticleOperations>(services =>
            services.GetRequiredService<LocalArticleOperations>()
        );
        registration.Pages.Add(
            new("reader", "Reader", "book", new(PluginProject.Id, "articles", AccessMode.Read), Order: 10)
        );
        registration.MapEndpoints = endpoints => endpoints.MapGrpcService<ArticleServiceEndpoint>();
    }
}
