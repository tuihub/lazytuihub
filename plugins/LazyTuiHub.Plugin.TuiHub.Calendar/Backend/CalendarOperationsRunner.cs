using System.Collections.Concurrent;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed class CalendarOperationsRunner(IWorkflowExecutor workflows, TimeSpan refreshInterval)
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> calendarGates = new(StringComparer.Ordinal);

    public TimeSpan RefreshInterval { get; } = refreshInterval;

    public async Task<SubscriptionApplyResult?> RefreshSubscriptionAsync(
        string calendarId,
        CancellationToken cancellationToken = default
    )
    {
        var gate = calendarGates.GetOrAdd(calendarId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            var results = await workflows.CollectAsync<SubscriptionApplyResult>(
                "calendar.sync-subscriptions",
                new CalendarSelection(CalendarId: calendarId),
                cancellationToken
            );
            return results.Count > 0 ? results[^1] : null;
        }
        finally
        {
            gate.Release();
        }
    }

    public Task RunAllSubscriptionsOnceAsync(CancellationToken cancellationToken = default) =>
        workflows.RunAsync("calendar.sync-subscriptions", new PipelineContext(Continuous: false), cancellationToken);
}
