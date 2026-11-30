using Microsoft.Extensions.Hosting;

namespace LazyTuiHub.Desktop.Mac;

public static class MacDesktop
{
    public static int Run(Func<IHost> createHost)
    {
        using var host = createHost();
        host.StartAsync().GetAwaiter().GetResult();
        new NativeWorkspace(host.Services).RunWindow(async () =>
        {
            try
            {
                await host.StopAsync(CancellationToken.None).ConfigureAwait(false);
            }
            finally
            {
                host.Dispose();
            }
        });
        return Environment.ExitCode;
    }
}
