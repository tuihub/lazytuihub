using System.Globalization;
using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal static class CalendarModule
{
    private const string Module = "calendar";

    public static void Register(
        NodeRegistration registry,
        CalendarStore store,
        ICalendarLedger ledger,
        IWebEventBroadcaster? broadcaster
    )
    {
        StreamNodes.RegisterOutput<SubscriptionApplyResult>(registry, "calendar.output", Module);

        StreamNodes.Transform<TimerTick, FetchRequest>(
            registry,
            "calendar.subscription-requests",
            Module,
            (_, context, _) =>
            {
                var selection = context.Run.Input as CalendarSelection;
                return store
                    .ListSubscriptionCalendars(selection?.CalendarId)
                    .Where(cal => !string.IsNullOrWhiteSpace(cal.SubscriptionUri))
                    .Select(cal => new DataPacket<FetchRequest>(
                        new(new(cal.SubscriptionUri), cal.Reference),
                        cal.Reference
                    ))
                    .ToAsyncEnumerable();
            }
        );

        registry.RegisterOwned<HttpDocument, SubscriptionApplyResult>(
            new(
                "calendar.apply-subscription",
                Module,
                [PortDescriptor.Stream<HttpDocument>(StreamNodes.Input)],
                [PortDescriptor.Stream<SubscriptionApplyResult>(StreamNodes.Output)],
                ExecutionTopology.PrimaryWorkspace,
                new(PluginProject.Id, CalendarStore.CalendarsResource, AccessMode.Write)
            ),
            (packet, _, _) =>
            {
                var calendarId = packet.Value.Source.Key;
                try
                {
                    var calendar = store.GetCalendar(calendarId);
                    var parsed = IcsCodec.Parse(packet.Value.Content.Span, calendar.TimeZone);
                    var outcome = store.ApplySubscriptionSnapshot(calendarId, parsed);
                    broadcaster?.Publish(PluginProject.Id, "calendar.changed", new { scope = "subscription" });
                    return Task.FromResult(new DataPacket<SubscriptionApplyResult>(outcome, packet.Value.Source));
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    store.RecordCalendarSyncError(calendarId, error.Message);
                    throw;
                }
            }
        );

        registry.RegisterOwned<PluginCalendarUpsertBatch, CalendarSyncResult>(
            new(
                "calendar.upsert-events",
                Module,
                [PortDescriptor.Stream<PluginCalendarUpsertBatch>(StreamNodes.Input)],
                [PortDescriptor.Stream<CalendarSyncResult>(StreamNodes.Output)],
                ExecutionTopology.PrimaryWorkspace,
                new(PluginProject.Id, CalendarStore.CalendarsResource, AccessMode.Write)
            ),
            (packet, _, _) =>
            {
                var result = ledger.UpsertPluginEvents(packet.Value);
                var reference = new DataReference("calendar.calendar", result.CalendarId, store.CurrentAccount);
                return Task.FromResult(new DataPacket<CalendarSyncResult>(result, reference));
            }
        );

        registry.RegisterOwned<PluginCalendarDeleteBatch, int>(
            new(
                "calendar.delete-events",
                Module,
                [PortDescriptor.Stream<PluginCalendarDeleteBatch>(StreamNodes.Input)],
                [PortDescriptor.Stream<int>(StreamNodes.Output)],
                ExecutionTopology.PrimaryWorkspace,
                new(PluginProject.Id, CalendarStore.CalendarsResource, AccessMode.Write)
            ),
            (packet, _, _) =>
            {
                var deleted = ledger.DeletePluginEvents(packet.Value);
                return Task.FromResult(new DataPacket<int>(deleted));
            }
        );
    }

    public static IEnumerable<PipelineDefinition> Pipelines(TimeSpan refreshInterval)
    {
        yield return StreamWorkflow.Chain(
            "calendar.sync-subscriptions",
            [
                PipelineNode.Create(
                    "timer",
                    "builtin.timer",
                    new { interval = refreshInterval.ToString("c", CultureInfo.InvariantCulture) },
                    pluginId: PluginProject.Core
                ),
                PipelineNode.Create("subscriptions", "calendar.subscription-requests"),
                PipelineNode.Create("fetch", "builtin.http-fetch", pluginId: PluginProject.Core),
                PipelineNode.Create("apply", "calendar.apply-subscription"),
                PipelineNode.Create("output", "calendar.output"),
            ]
        );
    }
}
