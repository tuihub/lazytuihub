using LazyTuiHub;
using LazyTuiHub.Api.Articles.V1;
using LazyTuiHub.Api.Rss.V1;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using LazyTuiHub.Plugin.TuiHub.Rss.Frontend;
using LazyTuiHub.Plugins;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Examples;

public static class RssDemo
{
    public static async Task RunAsync()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"lazytuihub-rss-demo-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var config = Path.Combine(directory, "config.toml");
        await File.WriteAllTextAsync(config, "workspace = \"{ConfigDir}\"\n");
        try
        {
            await using var app = ApplicationHost.Create(["--urls=http://127.0.0.1:0", "--config", config]);
            app.MapGet("/fixture.xml", () => Results.Text(RssFixture.FeedXml, "application/rss+xml"));
            var workspace = app.Services.GetRequiredService<WorkflowRuntime>();
            var headlines = 0;
            var articleType = workspace
                .Registry.Descriptors.Single(node => string.Equals(node.Type, "rss.parse", StringComparison.Ordinal))
                .Outputs.Single(port => string.Equals(port.Name, "output", StringComparison.Ordinal))
                .DataType;
            workspace.Registry.Registration.Register(
                new("demo.headlines", "another-business", [new("input", articleType, PortDelivery.Streaming)], []),
                async (context, token) =>
                {
                    await foreach (var input in context.ReadEventsAsync())
                    {
                        token.ThrowIfCancellationRequested();
                        if (input is StreamInput)
                            Interlocked.Increment(ref headlines);
                    }
                }
            );
            var ingestion = workspace.Get("rss.ingest");
            workspace.Register(
                ingestion with
                {
                    Nodes = [.. ingestion.Nodes, PipelineNode.Create("headlines", "demo.headlines")],
                    Edges = [.. ingestion.Edges, new("parse", "output", "headlines", "input")],
                    BufferCapacity = 1,
                },
                replace: true
            );
            await app.StartAsync(app.Lifetime.ApplicationStopping);
            try
            {
                await CompareAsync(app, () => headlines);
            }
            finally
            {
                await app.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task CompareAsync(WebApplication app, Func<int> headlineCount)
    {
        const int fixtureEntries = 2;
        const int refreshAttempts = 2;
        var cancellationToken = app.Lifetime.ApplicationStopping;
        var local = app.Services.GetRequiredService<IRssApi>();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var remote = new RssHttpClient(http);
        var remoteArticles = new ArticleHttpClient(http);
        var localArticles = app.Services.GetRequiredService<IArticleApi>();
        var request = new CreateFeedRequest
        {
            Feed = new() { Uri = new Uri(http.BaseAddress, "fixture.xml").AbsoluteUri, DisplayName = "MVP fixture" },
            RequestId = Guid.NewGuid().ToString("D"),
        };
        var feed = await remote.CreateFeedAsync(request, cancellationToken);
        Require(
            feed.Equals(await local.CreateFeedAsync(request, cancellationToken)),
            "Creation request deduplication differs."
        );
        var refresh = await remote.RefreshFeedAsync(new() { Name = feed.Name }, cancellationToken);
        Require(
            refresh.ProcessedArticleCount == fixtureEntries,
            "The ingestion pipeline did not process both entries."
        );
        var query = new ListArticlesRequest { Filter = $"source = \"{feed.Name}\"" };
        var articles = await remoteArticles.ListArticlesAsync(query, cancellationToken);
        Require(
            articles.Equals(await localArticles.ListArticlesAsync(query, cancellationToken)),
            "Local and HTTP articles differ."
        );
        Require(
            articles.Articles.Count == fixtureEntries
                && articles.Articles.Any(article => article.PublishTime is not null),
            "Missing entries or publication timestamps."
        );
        var article = articles.Articles[0];
        await remoteArticles.MarkArticleReadAsync(new() { Name = article.Name }, cancellationToken);
        await remote.RefreshFeedAsync(new() { Name = feed.Name }, cancellationToken);
        var counts = await remoteArticles.SummarizeArticlesAsync(new(), cancellationToken);
        var source = counts.SourceCounts.Single(c => c.Source.Equals(feed.Name, StringComparison.Ordinal));
        Require(
            counts.Equals(await localArticles.SummarizeArticlesAsync(new(), cancellationToken))
                && source.ArticleCount == fixtureEntries
                && source.UnreadCount == fixtureEntries - 1,
            "Source counts disagree with the visible articles."
        );
        Require(
            (await localArticles.GetArticleAsync(new() { Name = article.Name }, cancellationToken)).Read,
            "Refresh lost read state."
        );
        Require(
            (await remoteArticles.ListArticlesAsync(query, cancellationToken)).Articles.Count == fixtureEntries,
            "Refresh duplicated entries."
        );
        Require(
            headlineCount() >= fixtureEntries * refreshAttempts,
            "The cross-business branch did not receive every parsed entry."
        );
        await remoteArticles.MarkArticleUnreadAsync(new() { Name = article.Name }, cancellationToken);
        Require(
            !(await localArticles.GetArticleAsync(new() { Name = article.Name }, cancellationToken)).Read,
            "Unread did not cross the HTTP boundary."
        );
        var renamed = await remote.UpdateFeedAsync(
            new UpdateFeedRequest
            {
                Feed = new() { Name = feed.Name, DisplayName = "Renamed fixture" },
                UpdateMask = new() { Paths = { "display_name" } },
            },
            cancellationToken
        );
        Require(
            renamed.DisplayName is "Renamed fixture" && renamed.Uri.Equals(feed.Uri, StringComparison.Ordinal),
            "Updating the label changed other feed fields."
        );
        await remote.DeleteFeedAsync(new DeleteFeedRequest { Name = feed.Name }, cancellationToken);
        Require(
            (await local.ListFeedsAsync(new(), cancellationToken)).Feeds.Count == 0,
            "Unsubscribe left a live feed."
        );
        Require(
            (await remoteArticles.ListArticlesAsync(query, cancellationToken)).Articles.Count == fixtureEntries,
            "Unsubscribing removed collected articles."
        );
        Console.WriteLine(
            "RSS MVP: local = HTTP; SQLite deduplication and read state preserved; cross-business branch received every entry."
        );
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
