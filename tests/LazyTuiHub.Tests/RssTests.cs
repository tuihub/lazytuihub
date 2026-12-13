using System.Net;
using LazyTuiHub.Examples;
using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Plugin.TuiHub.Articles;
using LazyTuiHub.Plugin.TuiHub.Rss;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class RssTests
{
    [Fact]
    public async Task RefreshPersistsIdentitySearchAndReadStateAcrossRestart()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"lazytuihub-rss-test-{Guid.NewGuid():N}");
        using var handler = new FeedHandler();
        using var http = new HttpClient(handler);
        try
        {
            var path = Path.Combine(directory, "workspace.db");
            await using var app = PluginTestHost.Create(path, http);
            var workspace = app.Services.GetRequiredService<RssOperations>();
            var rssStore = app.Services.GetRequiredService<RssStore>();
            var articlesStore = app.Services.GetRequiredService<ArticleStore>();
            var request = new SubscribeFeed(
                string.Empty,
                new("https://example.com/feed.xml"),
                "Example",
                Guid.NewGuid().ToString("D")
            );
            var feed = rssStore.Subscribe(request);
            Assert.Equal(
                2,
                await workspace.RefreshAsync(new(feed.Id), cancellationToken: TestContext.Current.CancellationToken)
            );
            var articles = articlesStore.ReadArticles(new()).ToArray();
            Assert.Null(Assert.Single(app.Services.GetRequiredService<RssDetails>().Read()).ExpiresAt);
            Assert.Single(articlesStore.Search("streaming"));
            var article = articles[0];
            articlesStore.GetArticle(article.Id, markRead: true);

            await using var restartedApp = PluginTestHost.Create(path, http);
            var restarted = restartedApp.Services.GetRequiredService<RssOperations>();
            var restartedRssStore = restartedApp.Services.GetRequiredService<RssStore>();
            var restartedArticlesStore = restartedApp.Services.GetRequiredService<ArticleStore>();
            Assert.Equal(feed with { FeedTitle = "MVP fixture" }, restartedRssStore.Subscribe(request));
            handler.Xml = RssFixture.FeedXml.Replace("Hello streaming", "Updated title", StringComparison.Ordinal);
            Assert.Equal(
                2,
                await restarted.RefreshAsync(new(feed.Id), cancellationToken: TestContext.Current.CancellationToken)
            );
            var refreshed = restartedArticlesStore.ReadArticles(new()).ToArray();
            Assert.Equal(2, refreshed.Length);
            Assert.Empty(restartedArticlesStore.Search("streaming"));
            Assert.Single(restartedArticlesStore.Search("Updated"));
            Assert.Equal(2, restartedApp.Services.GetRequiredService<RssDetails>().Read().Count);
            Assert.True(refreshed.Single(value => value.Id == article.Id).IsRead);
            Assert.Contains(refreshed, value => value.Article.Title == "Updated title");
            Assert.Throws<RssConflictException>(() =>
                restartedRssStore.Subscribe(request with { Url = new("https://example.org/other") })
            );
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task LocalAndGeneratedHttpClientsExerciseTheSamePipelines() => await RssDemo.RunAsync();

    private sealed class FeedHandler : HttpMessageHandler
    {
        public string Xml { get; set; } = RssFixture.FeedXml;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Xml) });
    }
}
