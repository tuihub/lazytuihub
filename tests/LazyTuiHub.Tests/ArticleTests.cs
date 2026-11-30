using Grpc.Core;
using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Plugin.TuiHub.Articles;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class ArticleTests
{
    [Fact]
    public async Task IndependentSourceWritesThroughTheArticleNodeWithRssDisabled()
    {
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        await using (var initial = PluginTestHost.Create(workspace.Database, http))
            initial.Services.GetRequiredService<PluginRuntime>().SetEnabled("lazytuihub.plugin.tuihub.rss", false);
        await using var app = PluginTestHost.Create(workspace.Database, http);
        var workflows = app.Services.GetRequiredService<WorkflowRuntime>();
        var api = app.Services.GetRequiredService<IArticleApi>();
        var token = TestContext.Current.CancellationToken;
        StreamNodes.Source<ArticleDraft>(workflows.Registry.Registration, "notes.emit", "notes", (context, _) =>
            new[] { new DataPacket<ArticleDraft>((ArticleDraft)context.Run.Input!) }.ToAsyncEnumerable()
        );
        workflows.Save(
            new(
                "notes.import",
                [PipelineNode.Create("source", "notes.emit"), PipelineNode.Create("save", "articles.store")],
                [new("source", StreamNodes.Output, "save", StreamNodes.Input)]
            )
        );
        var first = new ArticleDraft("notebooks/a", "1", "Alpha", "", "Body", null);
        await workflows.RunAsync("notes.import", new(first), token);
        await workflows.RunAsync("notes.import", new(first with { Source = "notebooks/b", Title = "Beta" }), token);
        var all = await api.ListArticlesAsync(new(), token);
        Assert.Equal(2, all.Articles.Count);
        var article = Assert.Single(all.Articles, item => item.Source == first.Source);
        await api.MarkArticleReadAsync(new() { Name = article.Name }, token);
        await workflows.RunAsync("notes.import", new(first with { Title = "Revised" }), token);
        var query = ArticleFilters.ForSource(first.Source, "read = true");
        var revised = Assert.Single((await api.ListArticlesAsync(new() { Filter = query }, token)).Articles);
        Assert.Equal(article.Name, revised.Name);
        Assert.Equal("Revised", revised.Title);
        await api.MarkArticleUnreadAsync(new() { Name = article.Name }, token);
        var filter = ArticleFilters.ForSource(first.Source, "read = false AND \"Body\"");
        var found = await api.ListArticlesAsync(new() { Filter = filter, PageSize = 1 }, token);
        Assert.Equal(1, found.TotalSize);
        Assert.Equal(article.Name, Assert.Single(found.Articles).Name);
        var late = first with
        {
            EntryId = "late",
            Title = "Later publication",
            PublishedAt = DateTimeOffset.UnixEpoch.AddDays(2),
        };
        await workflows.RunAsync("notes.import", new(late), token);
        await workflows.RunAsync(
            "notes.import",
            new(late with { EntryId = "early", Title = "Earlier publication", PublishedAt = DateTimeOffset.UnixEpoch }),
            token
        );
        var newest = await api.ListArticlesAsync(new() { PageSize = 1 }, token);
        Assert.Equal(late.Title, Assert.Single(newest.Articles).Title);
        var next = await api.ListArticlesAsync(new() { PageSize = 1, PageToken = newest.NextPageToken }, token);
        Assert.Equal("Earlier publication", Assert.Single(next.Articles).Title);
        var undated = await api.ListArticlesAsync(new() { PageToken = next.NextPageToken }, token);
        Assert.Equal(2, undated.Articles.Count);
        Assert.Single(app.Services.GetRequiredService<ArticleStore>().Search("Revised"));
        Assert.Empty(app.Services.GetRequiredService<ArticleStore>().Search("Alpha"));
    }

    [Fact]
    public async Task MissingArticlePluginLeavesSubscriptionsAvailableAndExplainsRefreshFailure()
    {
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        File.Delete(
            Path.Combine(
                workspace.Plugins,
                "lazytuihub.plugin.tuihub.articles",
                "LazyTuiHub.Plugin.TuiHub.Articles.dll"
            )
        );
        await using var app = PluginTestHost.Create(workspace.Database, http, workspace.Plugins);
        var rss = app.Services.GetRequiredService<IRssApi>();
        var token = TestContext.Current.CancellationToken;
        var feed = await rss.CreateFeedAsync(new() { Feed = new() { Uri = "https://example.com/feed" } }, token);
        var error = await Assert.ThrowsAsync<RpcException>(() =>
            rss.RefreshFeedAsync(new() { Name = feed.Name }, token)
        );
        Assert.Equal(StatusCode.FailedPrecondition, error.StatusCode);
        Assert.Contains("articles.store", error.Status.Detail);
        Assert.Equal(feed, await rss.GetFeedAsync(new() { Name = feed.Name }, token));
        var workflows = app.Services.GetRequiredService<WorkflowRuntime>();
        StreamNodes.Source<HttpDocument>(workflows.Registry.Registration, "fixture.feed", "fixture", (_, _) =>
            new[]
            {
                new DataPacket<HttpDocument>(
                    new(
                        new Uri(feed.Uri),
                        "<rss><channel><item><guid>x</guid><title>Independent</title></item></channel></rss>"u8.ToArray(),
                        new("rss.feed", feed.Name)
                    )
                ),
            }.ToAsyncEnumerable()
        );
        StreamNodes.RegisterOutput<ArticleDraft>(workflows.Registry.Registration, "fixture.drafts", "fixture");
        workflows.Save(
            new(
                "fixture.parse",
                [
                    PipelineNode.Create("source", "fixture.feed"),
                    PipelineNode.Create("parse", "rss.parse"),
                    PipelineNode.Create("drafts", "fixture.drafts"),
                ],
                [
                    new("source", StreamNodes.Output, "parse", StreamNodes.Input),
                    new("parse", StreamNodes.Output, "drafts", StreamNodes.Input),
                ]
            )
        );
        var drafts = await workflows.CollectAsync<ArticleDraft>("fixture.parse", cancellationToken: token);
        Assert.Equal("Independent", Assert.Single(drafts).Title);
    }
}
