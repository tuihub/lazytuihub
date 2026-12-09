using System.Net;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Plugin.TuiHub.Rss;
using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using LazyTuiHub.Plugin.TuiHub.Rss.Frontend;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class ReaderFeedTests
{
    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.NotImplemented)]
    public async Task MissingOptionalRemoteRssLeavesTheArticleReaderAvailable(HttpStatusCode status)
    {
        using var handler = new StatusHandler(status);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://workspace.example/") };
        var sources = new RssArticleSources(new FeedOperations(new RssHttpClient(http)));
        var catalog = await sources.CatalogAsync(TestContext.Current.CancellationToken);
        Assert.False(catalog.CanSubscribe);
        Assert.Empty(catalog.Sources);
    }

    [Fact]
    public async Task OptionalRssDoesNotHideAuthenticationFailures()
    {
        using var handler = new StatusHandler(HttpStatusCode.Unauthorized);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://workspace.example/") };
        var sources = new RssArticleSources(new FeedOperations(new RssHttpClient(http)));
        await Assert.ThrowsAsync<RssApiException>(() => sources.CatalogAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FirstFetchFindsTheFeedTitleAndConcurrentRenameKeepsTheUserChoice()
    {
        using var workspace = new PluginWorkspace();
        using var handler = new FeedHandler();
        using var http = new HttpClient(handler);
        await using var app = PluginTestHost.Create(workspace.Database, http);
        var feeds = app.Services.GetRequiredService<IRssApi>();
        var articles = app.Services.GetRequiredService<IArticleApi>();
        var token = TestContext.Current.CancellationToken;
        var request = new LazyTuiHub.Api.Rss.V1.CreateFeedRequest
        {
            Feed = new() { Uri = "https://publisher.example/feed" },
            RequestId = Guid.NewGuid().ToString("D"),
        };
        var feed = await feeds.CreateFeedAsync(request, token);
        Assert.Equal("publisher.example", feed.DisplayName);
        await feeds.RefreshFeedAsync(new() { Name = feed.Name }, token);
        Assert.Equal("Publisher news", (await feeds.GetFeedAsync(new() { Name = feed.Name }, token)).DisplayName);
        Assert.Equal(feed.Name, (await feeds.CreateFeedAsync(request, token)).Name);

        handler.Pause = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var refreshing = feeds.RefreshFeedAsync(new() { Name = feed.Name }, token);
        if (ReferenceEquals(await Task.WhenAny(handler.Entered.Task, refreshing).WaitAsync(token), refreshing))
        {
            await refreshing;
            Assert.Fail("The refresh completed without fetching the subscription.");
        }
        try
        {
            await feeds.UpdateFeedAsync(
                new()
                {
                    Feed = new() { Name = feed.Name, DisplayName = "My reading list" },
                },
                token
            );
        }
        finally
        {
            handler.Pause.TrySetResult();
            await refreshing;
        }
        Assert.Equal("My reading list", (await feeds.GetFeedAsync(new() { Name = feed.Name }, token)).DisplayName);
        var cleared = await feeds.UpdateFeedAsync(new() { Feed = new() { Name = feed.Name } }, token);
        Assert.Equal("Publisher news", cleared.DisplayName);

        var filter = ArticleFilters.ForSource(feed.Name, "read = false AND \"reader\"");
        Assert.Single((await articles.ListArticlesAsync(new() { Filter = filter }, token)).Articles);
        Assert.Empty((await articles.ListArticlesAsync(new() { Filter = "\"eade\"" }, token)).Articles);
    }

    private sealed class FeedHandler : HttpMessageHandler
    {
        public TaskCompletionSource? Pause { get; set; }
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (Pause is { } pause)
            {
                Entered.TrySetResult();
                await pause.Task.WaitAsync(cancellationToken);
            }
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "<rss><channel><title>Publisher news</title><item><guid>one</guid><title>Native reader</title><description>Readable content</description></item></channel></rss>"
                ),
            };
        }
    }

    private sealed class StatusHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(new HttpResponseMessage(status));
    }
}
