using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

public sealed class FeedSubscriptions(IWorkflowExecutor workflows, IRssApi api)
{
    public async Task<string> FollowAsync(Uri url, string title, bool refresh, CancellationToken token)
    {
        var feeds = await workflows.CollectAsync<FeedRecord>(
            "rss.follow",
            new SubscribeFeed("", url, title, ""),
            token
        );
        var name = "feeds/" + feeds.Single().Id;
        if (refresh)
            await api.RefreshFeedAsync(new() { Name = name }, token);
        return name;
    }
}
