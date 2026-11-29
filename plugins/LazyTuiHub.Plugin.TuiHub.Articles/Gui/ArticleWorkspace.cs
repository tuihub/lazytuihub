using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop;

internal sealed class ArticleWorkspace(ArticleOperations articles, Func<IArticleSources?>? findSources = null)
    : IWorkspacePage
{
    private const string Source = "source";
    private const string ReadState = "read";
    private const string Subscribe = "subscribe";
    private const string Fetch = "fetch";
    private const string MarkRead = "mark-read";

    public async Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
    {
        var source = query.Filter(Source);
        var result = await articles.List(token, source, query.Filter(ReadState), pageToken: query.Cursor);
        List<UiAction> actions = [];
        List<UiFilter> filters =
        [
            new(
                ReadState,
                "Reading status",
                [new("", "All articles"), new("read = false", "Unread"), new("read = true", "Read")]
            ),
        ];
        if (findSources?.Invoke() is { } feeds)
        {
            var sources = await feeds.ListAsync(token);
            filters.Insert(
                0,
                new(Source, "Source", [new("", "All sources"), .. sources.Select(f => new UiChoice(f.Name, f.Title))])
            );
            actions.Add(
                new(
                    Subscribe,
                    "Add Subscription",
                    [new("url", "Feed URL"), new("title", "Title (optional)")],
                    Icon: "ActionIconAdd"
                )
            );
            if (source.Length > 0)
                actions.Add(new(Fetch, "Fetch Articles", Icon: "ActionIconDownload"));
        }
        return new(
            result.Articles.Select(a => new UiItem(a.Name, Title(a.Title), a.Uri)).ToArray(),
            "No articles in this view.",
            actions,
            filters,
            result.NextPageToken
        );
    }

    public async Task<UiDetail> InspectAsync(string item, CancellationToken token)
    {
        var article = await articles.Get(item, token);
        return new(Title(article.Title), article.Content, article.Read ? [] : [new(MarkRead, "Mark as Read")]);
    }

    public async Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        if (action is MarkRead)
        {
            await articles.Read(item, token);
            return "Marked as read.";
        }
        var sources = findSources?.Invoke() ?? throw new InvalidOperationException("Subscriptions are unavailable.");
        if (action is Subscribe)
        {
            await sources.SubscribeAsync(fields["url"], fields["title"], token);
            return "Subscription added.";
        }
        if (action is Fetch)
            return $"Fetched {await sources.RefreshAsync(fields[Source], token)} articles.";
        throw new ArgumentException("Unknown article action.", nameof(action));
    }

    private static string Title(string title) => string.IsNullOrWhiteSpace(title) ? "Untitled article" : title;
}
