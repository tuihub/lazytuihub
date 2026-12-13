using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace LazyTuiHub.Plugins;

public sealed class RetentionCleanupService(RetentionRuntime retention, IConfiguration configuration)
    : BackgroundService
{
    private static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = configuration.GetValue<TimeSpan?>("Dao:CleanupInterval") ?? DefaultInterval;
        if (interval <= TimeSpan.Zero)
            throw new InvalidOperationException("Dao:CleanupInterval must be positive.");

        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                retention.Clean(DateTimeOffset.UtcNow, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal host shutdown.
        }
    }
}
