using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal static class ArticleModule
{
    private const string Module = "articles";

    public static void Register(NodeRegistration registry, ArticleStore store) =>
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
                return Task.FromResult(new DataPacket<ArticleRecord>(article, article.Reference));
            }
        );
}
