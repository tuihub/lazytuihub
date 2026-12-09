using System.Net;
using Grpc.Core;
using LazyTuiHub.Api.Rss.V1;
using LazyTuiHub.Plugin.TuiHub.Articles;
using LazyTuiHub.Plugin.TuiHub.Rss.Frontend;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

internal sealed class RssArticleSources(FeedOperations feeds) : IArticleSources
{
    public async Task<ArticleSourceCatalog> CatalogAsync(CancellationToken token)
    {
        var result = new List<ArticleSource>();
        var access = await AccessAsync(token);
        if (access is null)
            return new([], false);
        var next = string.Empty;
        do
        {
            var page = await feeds.Feeds(token, next);
            result.AddRange(
                page.Feeds.Select(feed => new ArticleSource(
                    feed.Name,
                    string.IsNullOrEmpty(feed.DisplayName) ? feed.Uri : feed.DisplayName,
                    feed.CanManage,
                    feed.Uri
                ))
            );
            next = page.NextPageToken;
        } while (!string.IsNullOrEmpty(next));
        return new(result, access.CanSubscribe);
    }

    private async Task<CheckFeedAccessResponse?> AccessAsync(CancellationToken token)
    {
        try
        {
            return await feeds.Access(token);
        }
        catch (RssApiException error)
            when (error.StatusCode == (int)HttpStatusCode.NotFound
                || error.StatusCode == (int)HttpStatusCode.NotImplemented
            )
        {
            return null;
        }
        catch (RpcException error) when (error.StatusCode is StatusCode.Unimplemented or StatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<string> SubscribeAsync(string url, string title, CancellationToken token) =>
        (await feeds.Add(url, token, title)).Name;

    public async Task RenameAsync(string source, string title, CancellationToken token) =>
        await feeds.Rename(source, title, token);

    public Task UnsubscribeAsync(string source, CancellationToken token) => feeds.Unsubscribe(source, token);

    public async Task<int> RefreshAsync(string source, CancellationToken token) =>
        (await feeds.Refresh(source, token)).ProcessedArticleCount;
}
