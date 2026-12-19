using LazyTuiHub.Api.Rss.V1;
using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using LazyTuiHub.Plugin.TuiHub.Rss.Frontend;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Examples;

internal static class ApiDemo
{
    public static async Task RunAsync()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"lazytuihub-api-demo-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var config = Path.Combine(directory, "config.toml");
        await File.WriteAllTextAsync(config, "workspace = \"{ConfigDir}\"\n");
        try
        {
            await using var app = ApplicationHost.Create(["--urls=http://127.0.0.1:0", "--config", config]);
            await app.StartAsync(app.Lifetime.ApplicationStopping);
            try
            {
                var cancellationToken = app.Lifetime.ApplicationStopping;
                var local = app.Services.GetRequiredService<IRssApi>();
                using var httpClient = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
                var remote = new RssHttpClient(httpClient);

                var names = new[] { string.Empty, "Ada", "世界" };
                for (var index = 0; index < names.Length; index++)
                {
                    var created = await local.CreateFeedAsync(
                        new CreateFeedRequest
                        {
                            Feed = new Feed
                            {
                                Uri = $"https://example.com/feed-{index}.xml",
                                DisplayName = names[index],
                            },
                        },
                        cancellationToken
                    );
                    var request = new GetFeedRequest { Name = created.Name };
                    var localReply = await local.GetFeedAsync(request, cancellationToken);
                    var remoteReply = await remote.GetFeedAsync(request, cancellationToken);
                    if (!localReply.Equals(remoteReply))
                        throw new InvalidOperationException("Local and HTTP feed responses differ.");

                    Console.WriteLine($"Local = HTTP: {localReply.Name} ({localReply.DisplayName})");
                }

                var localList = await local.ListFeedsAsync(new ListFeedsRequest(), cancellationToken);
                var remoteList = await remote.ListFeedsAsync(new ListFeedsRequest(), cancellationToken);
                if (!localList.Equals(remoteList))
                    throw new InvalidOperationException("Local and HTTP feed list responses differ.");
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
}
