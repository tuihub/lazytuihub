namespace LazyTuiHub.Plugin.TuiHub.Calendar;

public interface ICalendarLedger
{
    string EnsurePluginCalendar(PluginCalendarSpec spec);
    CalendarSyncResult UpsertPluginEvents(PluginCalendarUpsertBatch batch);
    int DeletePluginEvents(PluginCalendarDeleteBatch batch);
}
