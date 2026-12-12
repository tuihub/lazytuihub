using Microsoft.Extensions.Hosting;

namespace LazyTuiHub.Plugins;

public sealed class PluginTaskService(PluginRuntime plugins, IServiceProvider services) : BackgroundService
{
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        plugins.Tasks.MarkUnstartedStopped();
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        plugins.Tasks.RunAsync(services, stoppingToken);
}
