using LazyTuiHub.Plugin.TuiHub.Articles;
using LazyTuiHub.Plugin.TuiHub.Rss.Frontend;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

internal sealed class RssArticleSources(FeedOperations feeds) : IArticleSources
{
    public async Task<ArticleSourceCatalog> CatalogAsync(CancellationToken token)
    {
        var result = new List<ArticleSource>();
        var access = await feeds.Access(token);
        var next = string.Empty;
        do
        {
            var page = await feeds.Feeds(token, next);
            result.AddRange(
                page.Feeds.Select(feed => new ArticleSource(
                    feed.Name,
                    string.IsNullOrEmpty(feed.DisplayName) ? feed.Uri : feed.DisplayName,
                    feed.Uri,
                    feed.CanManage
                ))
            );
            next = page.NextPageToken;
        } while (!string.IsNullOrEmpty(next));
        return new(result, access.CanSubscribe);
    }

    public Task RenameAsync(string name, string title, CancellationToken token) => feeds.Rename(name, title, token);

    public Task UnsubscribeAsync(string name, CancellationToken token) => feeds.Unsubscribe(name, token);

    public async Task<string> SubscribeAsync(string url, string title, CancellationToken token) =>
        (await feeds.Add(url, token, title)).Name;

    public async Task<int> RefreshAsync(string source, CancellationToken token) =>
        (await feeds.Refresh(source, token)).ProcessedArticleCount;
}
