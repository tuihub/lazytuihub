using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal static class ArticleModule
{
    private const string Module = "articles";

    public static void Register(
        NodeRegistration registry,
        ArticleStore store,
        IWebEventBroadcaster? broadcaster = null
    ) =>
        registry.RegisterOwned<ArticleDraft, ArticleRecord>(
            new(
                "articles.store",
                Module,
                [PortDescriptor.Stream<ArticleDraft>(StreamNodes.Input)],
                [PortDescriptor.Stream<ArticleRecord>(StreamNodes.Output)],
                ExecutionTopology.PrimaryWorkspace,
                new(PluginProject.Id, "articles", AccessMode.Write)
            ),
            (packet, _, _) =>
            {
                var article = store.Save(packet.Value);
                broadcaster?.Publish(PluginProject.Id, "articles.ingested");
                return Task.FromResult(new DataPacket<ArticleRecord>(article, article.Reference));
            }
        );
}
