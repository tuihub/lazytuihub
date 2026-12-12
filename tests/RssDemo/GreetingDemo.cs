using LazyTuiHub.Api.Greeting.V1;
using LazyTuiHub.Plugin.TuiHub.Core.Api;
using LazyTuiHub.Plugin.TuiHub.Core.Frontend;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Examples;

internal static class GreetingDemo
{
    public static async Task RunAsync()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"lazytuihub-greeting-demo-{Guid.NewGuid():N}");
        try
        {
            await using var app = ApplicationHost.Create([
                "--urls=http://127.0.0.1:0",
                "--database",
                Path.Combine(directory, "workspace.db"),
            ]);
            await app.StartAsync(app.Lifetime.ApplicationStopping);
            try
            {
                var cancellationToken = app.Lifetime.ApplicationStopping;
                var local = app.Services.GetRequiredService<IGreetingApi>();
                using var httpClient = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
                var remote = new GreetingHttpClient(httpClient);

                foreach (var recipient in new[] { string.Empty, "Ada", "世界" })
                {
                    var request = new GenerateGreetingRequest { Recipient = recipient };
                    var localReply = await local.GenerateGreetingAsync(request, cancellationToken);
                    var remoteReply = await remote.GenerateGreetingAsync(request, cancellationToken);
                    if (!localReply.Equals(remoteReply))
                        throw new InvalidOperationException("Local and HTTP greetings differ.");

                    Console.WriteLine($"Local = HTTP: {localReply.Message}");
                }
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
