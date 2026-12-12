using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed class CalendarLedger(CalendarStore store, IWebEventBroadcaster? broadcaster) : ICalendarLedger
{
    public string EnsurePluginCalendar(PluginCalendarSpec spec)
    {
        var calendar = store.EnsurePluginCalendar(spec);
        broadcaster?.Publish(PluginProject.Id, "calendar.changed", new { scope = "plugin_calendar" });
        return calendar.Id;
    }

    public CalendarSyncResult UpsertPluginEvents(PluginCalendarUpsertBatch batch)
    {
        var result = store.UpsertPluginEvents(batch);
        broadcaster?.Publish(PluginProject.Id, "calendar.changed", new { scope = "plugin_events" });
        return result;
    }

    public int DeletePluginEvents(PluginCalendarDeleteBatch batch)
    {
        var removed = store.DeletePluginEvents(batch);
        if (removed > 0)
            broadcaster?.Publish(PluginProject.Id, "calendar.changed", new { scope = "plugin_events" });
        return removed;
    }
}
