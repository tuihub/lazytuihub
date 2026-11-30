using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop;

internal sealed class ArticleWorkspace(ArticleOperations articles, Func<IArticleSources?>? findSources = null)
    : IWorkspacePage
{
    private const string TitleField = "title";
    private const string SourcePrefix = "source/";
    private const string Scope = "scope";
    private const string Today = "today";
    private const string Unread = "unread";
    private const string Subscribe = "subscribe";
    private const string Fetch = "fetch";
    private readonly ConcurrentDictionary<string, string> fetchErrors = new(StringComparer.Ordinal);
    private static readonly UiChoice[] Views =
    [
        new(Unread, "Unread", "tray"),
        new(Today, "Today", "calendar"),
        new("all", "All Articles", "tray.full"),
    ];
    private IReadOnlyDictionary<string, string> sourceTitles = new Dictionary<string, string>(StringComparer.Ordinal);
    public bool SearchesCollection => true;
    public IReadOnlyList<UiFilter> Navigation => [new(Scope, "Reader", Views, true)];

    public async Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
    {
        var scope = query.Filter(Scope);
        var source = scope.StartsWith(SourcePrefix, StringComparison.Ordinal) ? scope[SourcePrefix.Length..] : null;
        List<string> clauses = [];
        if (scope is "" or Unread)
            clauses.Add("read = false");
        if (scope is Today)
            clauses.Add(TodayFilter());
        if (query.Text.Length > 0)
            clauses.Add(JsonSerializer.Serialize(query.Text));
        var allSearch = query.Text.Length > 0 && query.Filter("search-scope") is "all";
        var result = await articles.List(
            token,
            allSearch ? null : source,
            allSearch ? JsonSerializer.Serialize(query.Text) : string.Join(" AND ", clauses),
            pageToken: query.Cursor
        );
        var feeds = findSources?.Invoke();
        var catalog = feeds is null ? null : await feeds.CatalogAsync(token);
        var sources = catalog?.Sources ?? [];
        var titles = sources.ToDictionary(f => f.Name, f => f.Title, StringComparer.Ordinal);
        Volatile.Write(ref sourceTitles, titles);
        var actions = SourceActions(
            catalog,
            sources.FirstOrDefault(f => f.Name.Equals(source, StringComparison.Ordinal))
        );
        var counts = (await articles.Summary(token)).SourceCounts.ToDictionary(c => c.Source, StringComparer.Ordinal);
        var unreadCount = counts.Values.Sum(c => c.UnreadCount);
        var today =
            scope is Today && query.Text.Length == 0
                ? result.TotalSize
                : (await articles.List(token, filter: TodayFilter(), pageSize: 1)).TotalSize;
        if (unreadCount > 0 && result.Articles.Any(a => a.CanChangeReadState))
            actions.Add(
                new(
                    "mark-all",
                    "Mark All Read",
                    DataLossNotice: "Mark all writable unread articles in this view as read?"
                )
            );
        return new(
            result
                .Articles.Select(a => new UiItem(
                    a.Name,
                    Title(a.Title),
                    Summary(a.Content, a.Uri),
                    Byline: new(
                        titles.GetValueOrDefault(a.Source, a.Source),
                        a.PublishTime?.ToDateTimeOffset(),
                        !a.Read
                    )
                ))
                .ToArray(),
            source is not null && fetchErrors.TryGetValue(source, out var reason)
                ? reason
                : (sources.Count, feeds) switch
                {
                    (0, null) => "No articles. Enable RSS to add subscriptions.",
                    (0, _) when catalog?.CanSubscribe == true =>
                        "Add a feed address to fetch its first articles and keep them in this workspace.",
                    _ => "No articles in this view.",
                },
            actions,
            [
                new(
                    Scope,
                    "Reader",
                    Sidebar(sources, counts, today),
                    true,
                    "Subscriptions",
                    catalog?.CanSubscribe == true ? new(Subscribe, "Add Subscription…") : null
                ),
                new("search-scope", "Search", [new("current", "Current view"), new("all", "All articles")]),
            ],
            result.NextPageToken,
            Presentation: "stream",
            EmptyAction: EmptyAction(catalog, source),
            Total: result.TotalSize
        );
    }

    private UiChoice? EmptyAction(ArticleSourceCatalog? catalog, string? source)
    {
        if (catalog is { CanSubscribe: true, Sources.Count: 0 })
            return new(Subscribe, "Add First Subscription…");
        return
            source is not null
            && fetchErrors.ContainsKey(source)
            && catalog?.Sources.Any(s => s.Name.Equals(source, StringComparison.Ordinal) && s.CanManage) == true
            ? new(Fetch, "Retry Fetch")
            : null;
    }

    private static string Summary(string content, string address)
    {
        var blocks = ArticleBody.Read(content, address);
        return blocks.Count == 0 ? "" : string.Concat(blocks[0].Runs.Select(r => r.Text)).Trim();
    }

    private UiChoice[] Sidebar(
        IReadOnlyList<ArticleSource> sources,
        IReadOnlyDictionary<string, LazyTuiHub.Api.Articles.V1.ArticleSourceCount> counts,
        int today
    )
    {
        return Views
            .Select(v =>
                v with
                {
                    Count = v.Id switch
                    {
                        Unread => counts.Values.Sum(c => c.UnreadCount),
                        Today => today,
                        _ => counts.Values.Sum(c => c.ArticleCount),
                    },
                }
            )
            .Concat(
                sources.Select(s => new UiChoice(
                    SourcePrefix + s.Name,
                    s.Title,
                    fetchErrors.ContainsKey(s.Name) ? "exclamationmark.triangle" : "dot.radiowaves.left.and.right",
                    Count: counts.GetValueOrDefault(s.Name)?.UnreadCount ?? 0,
                    Commands: s.CanManage
                        ? [new(Fetch, "Refresh"), new("rename", "Rename…"), new("unsubscribe", "Unsubscribe…")]
                        : [],
                    CopyValue: s.Uri
                ))
            )
            .ToArray();
    }

    private static List<UiAction> SourceActions(ArticleSourceCatalog? catalog, ArticleSource? source)
    {
        List<UiAction> actions = [];
        if (catalog?.CanSubscribe == true)
            actions.Add(
                new(
                    Subscribe,
                    "Add Subscription",
                    [new("url", "Feed URL"), new(TitleField, "Title (optional)")],
                    Icon: "ActionIconAdd"
                )
            );
        if (source is { CanManage: true })
        {
            actions.Add(new(Fetch, "Refresh Subscription", Icon: "ActionIconDownload"));
            actions.Add(new("rename", "Rename Subscription", [new(TitleField, "Title", Value: source.Title)]));
            actions.Add(
                new(
                    "unsubscribe",
                    "Unsubscribe",
                    DataLossNotice: "This feed will stop updating. Collected articles stay in Reader."
                )
            );
        }
        return actions;
    }

    public async Task<UiDetail> InspectAsync(string item, CancellationToken token)
    {
        var a = await articles.Get(item, token);
        var toggle = a.Read
            ? new UiAction("mark-unread", "Mark as Unread", RetainDetail: true, Role: "toggleRead")
            : new UiAction("mark-read", "Mark as Read", RetainDetail: true, Role: "toggleRead");
        return new(
            Title(a.Title),
            "",
            a.CanChangeReadState ? [toggle] : [],
            Blocks: ArticleBody.Read(a.Content, a.Uri),
            Link: a.Uri,
            Byline: new(
                Volatile.Read(ref sourceTitles).GetValueOrDefault(a.Source, a.Source),
                a.PublishTime?.ToDateTimeOffset(),
                !a.Read
            )
        );
    }

    public async Task<UiActionResult> ExecuteAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        if (action is "unsubscribe")
        {
            var source = fields[Scope][SourcePrefix.Length..];
            await Sources().UnsubscribeAsync(source, token);
            fetchErrors.TryRemove(source, out _);
            return new("Unsubscribed.", new Dictionary<string, string>(StringComparer.Ordinal) { [Scope] = "all" });
        }
        if (action is not Subscribe)
            return new(await InvokeAsync(action, item, fields, token));
        var feeds = Sources();
        var name = await feeds.SubscribeAsync(fields["url"], fields[TitleField], token);
        var filters = new Dictionary<string, string>(StringComparer.Ordinal) { [Scope] = SourcePrefix + name };
        return new("Subscription saved. " + await RefreshAsync(name, token), filters);
    }

    private async Task<string> RefreshAsync(string source, CancellationToken token)
    {
        try
        {
            var count = await Sources().RefreshAsync(source, token);
            fetchErrors.TryRemove(source, out _);
            return $"Fetched {count} articles.";
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            var message = "Fetch failed. " + error.Message;
            fetchErrors[source] = message;
            return message;
        }
    }

    public async Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        switch (action)
        {
            case "mark-all":
                return await MarkAll(fields, token);
            case "mark-read":
                await articles.Read(item, token);
                return "Marked as read.";
            case "mark-unread":
                await articles.Unread(item, token);
                return "Marked as unread.";
            case "rename":
                await Sources().RenameAsync(fields[Scope][SourcePrefix.Length..], fields[TitleField], token);
                return "Subscription renamed.";
            case Fetch:
                return await RefreshAsync(fields[Scope][SourcePrefix.Length..], token);
            case Subscribe:
                return (await ExecuteAsync(action, item, fields, token)).Notice;
            default:
                throw new ArgumentException("Unknown article action.", nameof(action));
        }
    }

    private async Task<string> MarkAll(IReadOnlyDictionary<string, string> fields, CancellationToken token)
    {
        var scope = fields.GetValueOrDefault(Scope) ?? Unread;
        var text = fields.GetValueOrDefault("search") ?? "";
        var allSearch = text.Length > 0 && fields.GetValueOrDefault("search-scope") is "all";
        var source =
            !allSearch && scope.StartsWith(SourcePrefix, StringComparison.Ordinal)
                ? scope[SourcePrefix.Length..]
                : null;
        List<string> clauses = ["read = false"];
        if (!allSearch && scope is Today)
            clauses.Add(TodayFilter());
        if (text.Length > 0)
            clauses.Add(JsonSerializer.Serialize(text));
        var filter = string.Join(" AND ", clauses);
        var cursor = string.Empty;
        var count = 0;
        do
        {
            var page = await articles.List(token, source, filter, pageToken: cursor);
            foreach (var article in page.Articles.Where(a => a.CanChangeReadState))
            {
                await articles.Read(article.Name, token);
                count++;
            }
            cursor = page.NextPageToken;
        } while (cursor.Length > 0);
        return $"Marked {count} articles as read.";
    }

    private static string TodayFilter() =>
        "publish_time >= "
        + JsonSerializer.Serialize(new DateTimeOffset(DateTime.Today).ToString("O", CultureInfo.InvariantCulture));

    private IArticleSources Sources() =>
        findSources?.Invoke() ?? throw new InvalidOperationException("Subscriptions are unavailable.");

    private static string Title(string title) => string.IsNullOrWhiteSpace(title) ? "Untitled article" : title;
}
