using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed partial class CalendarRefreshWorker(
    CalendarOperationsRunner runner,
    CalendarStore store,
    CalDavSyncService calDavSync,
    IWebEventBroadcaster? broadcaster,
    ILogger<CalendarRefreshWorker> logger
)
{
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(runner.RefreshInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RefreshSubscriptionsAsync(stoppingToken);
            await RefreshCalDavConnectionsAsync(stoppingToken);
        }
    }

    private async Task RefreshSubscriptionsAsync(CancellationToken token)
    {
        try
        {
            await runner.RunAllSubscriptionsOnceAsync(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (PipelineExecutionException exception)
        {
            LogSubscriptionPipelineFailure(logger, exception.NodeId, exception);
        }
        catch (Exception exception)
        {
            LogSubscriptionFailure(logger, exception);
        }
    }

    private async Task RefreshCalDavConnectionsAsync(CancellationToken token)
    {
        IReadOnlyList<CalDavConnectionRecord> connections;
        try
        {
            connections = store.ListCalDavConnections();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCalDavFailure(logger, "list", exception);
            return;
        }

        foreach (var connectionId in connections.Select(conn => conn.Id))
        {
            if (token.IsCancellationRequested)
                return;
            try
            {
                var (_, _, processed) = await calDavSync.SyncConnectionAsync(connectionId, force: false, token);
                if (processed > 0)
                    broadcaster?.Publish(PluginProject.Id, "calendar.changed", new { scope = "caldav" });
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogCalDavFailure(logger, connectionId, exception);
            }
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Calendar subscription pipeline failed at {NodeId}; retrying on the next refresh interval."
    )]
    private static partial void LogSubscriptionPipelineFailure(ILogger logger, string nodeId, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Calendar subscription refresh failed; retrying on the next refresh interval."
    )]
    private static partial void LogSubscriptionFailure(ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "CalDAV background sync failed for connection {ConnectionId}; retrying on the next refresh interval."
    )]
    private static partial void LogCalDavFailure(ILogger logger, string connectionId, Exception exception);
}
