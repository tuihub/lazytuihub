using Microsoft.Extensions.Hosting;

namespace LazyTuiHub.Desktop.Mac;

public static class MacDesktop
{
    public static int Run(Func<IHost> createHost)
    {
        using var host = createHost();
        host.StartAsync().GetAwaiter().GetResult();
        new NativeWorkspace(host.Services).RunWindow(() =>
        {
            try
            {
                host.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
            finally
            {
                host.Dispose();
            }
        });
        return Environment.ExitCode;
    }
}
