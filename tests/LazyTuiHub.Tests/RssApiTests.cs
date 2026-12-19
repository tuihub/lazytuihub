using System.Net;
using System.Text.Json;
using Grpc.Core;
using LazyTuiHub.Api.Rss.V1;
using LazyTuiHub.Examples;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using LazyTuiHub.Plugin.TuiHub.Rss.Frontend;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class RssApiTests
{
    [Fact]
    public async Task PaginationErrorsAndRequestIdsSurviveHttpAndRestart()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"lazytuihub-api-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var config = Path.Combine(directory, "config.toml");
        await File.WriteAllTextAsync(config, "workspace = \"{ConfigDir}\"\n", TestContext.Current.CancellationToken);
        var request = new CreateFeedRequest { RequestId = Guid.NewGuid().ToString("D") };
        var token = TestContext.Current.CancellationToken;
        Feed saved;
        string pageToken;
        try
        {
            await using (var app = ApplicationHost.Create(["--urls=http://127.0.0.1:0", "--config", config]))
            {
                app.MapGet("/fixture", () => Results.Text(RssFixture.FeedXml, "application/rss+xml"));
                await app.StartAsync(cancellationToken: token);
                try
                {
                    using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
                    IRssApi remote = new RssHttpClient(http);
                    var articleApi = new ArticleHttpClient(http);
                    foreach (var api in new[] { app.Services.GetRequiredService<IRssApi>(), remote })
                    {
                        var missing = await Assert.ThrowsAsync<RpcException>(() =>
                            api.GetFeedAsync(new() { Name = "feeds/" }, token)
                        );
                        Assert.Equal(StatusCode.InvalidArgument, missing.StatusCode);
                    }
                    request.Feed = new()
                    {
                        Uri = new Uri(http.BaseAddress, "fixture").AbsoluteUri,
                        DisplayName = "API fixture",
                    };
                    saved = await remote.CreateFeedAsync(request, cancellationToken: token);
                    Assert.Equal(
                        saved,
                        await remote.GetFeedAsync(new() { Name = saved.Name }, cancellationToken: token)
                    );
                    await remote.RefreshFeedAsync(new() { Name = saved.Name }, cancellationToken: token);
                    var first = await articleApi.ListArticlesAsync(
                        new() { Filter = ArticleFilters.ForSource(saved.Name), PageSize = 1 },
                        cancellationToken: token
                    );
                    Assert.Single(first.Articles);
                    Assert.NotEmpty(first.NextPageToken);
                    pageToken = first.NextPageToken;
                    var second = await articleApi.ListArticlesAsync(
                        new()
                        {
                            Filter = ArticleFilters.ForSource(saved.Name),
                            PageSize = 5,
                            PageToken = pageToken,
                        },
                        cancellationToken: token
                    );
                    Assert.Single(second.Articles);
                    Assert.NotEqual(first.Articles[0].Name, second.Articles[0].Name);
                    Assert.Empty(second.NextPageToken);

                    var error = await Assert.ThrowsAsync<ArticleApiException>(() =>
                        articleApi.ListArticlesAsync(
                            new()
                            {
                                Filter = ArticleFilters.ForSource(saved.Name, "read = false"),
                                PageToken = pageToken,
                            },
                            cancellationToken: token
                        )
                    );
                    Assert.Equal((int)HttpStatusCode.BadRequest, error.StatusCode);
                    using var details = JsonDocument.Parse(Assert.IsType<string>(error.Response));
                    Assert.Contains(details.RootElement.GetProperty("details").EnumerateArray(), value =>
                        value.GetProperty("reason").GetString() == "INVALID_PAGE_TOKEN"
                    );

                    var invalid = await Assert.ThrowsAsync<RssApiException>(() =>
                        remote.CreateFeedAsync(
                            new() { Feed = request.Feed, RequestId = Guid.Empty.ToString("D") },
                            cancellationToken: token
                        )
                    );
                    Assert.Equal((int)HttpStatusCode.BadRequest, invalid.StatusCode);
                    var duplicate = await Assert.ThrowsAsync<RssApiException>(() =>
                        remote.CreateFeedAsync(new() { Feed = request.Feed }, cancellationToken: token)
                    );
                    Assert.Equal((int)HttpStatusCode.Conflict, duplicate.StatusCode);
                }
                finally
                {
                    await app.StopAsync(cancellationToken: CancellationToken.None);
                }
            }
            await using var restarted = ApplicationHost.Create(["--urls=http://127.0.0.1:0", "--config", config]);
            var local = restarted.Services.GetRequiredService<IRssApi>();
            Assert.Equal(saved, await local.CreateFeedAsync(request, cancellationToken: token));
            Assert.Single(
                (
                    await restarted
                        .Services.GetRequiredService<IArticleApi>()
                        .ListArticlesAsync(
                            new() { Filter = ArticleFilters.ForSource(saved.Name), PageToken = pageToken },
                            cancellationToken: token
                        )
                ).Articles
            );
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }
}
