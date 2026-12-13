using LazyTuiHub.Plugin.TuiHub.Rss.Api;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

public sealed class FeedSubscriptions
{
    private readonly RssStore store;
    private readonly IRssApi api;

    internal FeedSubscriptions(RssStore store, IRssApi api)
    {
        this.store = store;
        this.api = api;
    }

    public async Task<string> FollowAsync(Uri url, string title, bool refresh, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var feed = store.Subscribe(new SubscribeFeed("", url, title, ""), reuseUrl: true);
        var name = "feeds/" + feed.Id;
        if (refresh)
            await api.RefreshFeedAsync(new() { Name = name }, token);
        return name;
    }
}
