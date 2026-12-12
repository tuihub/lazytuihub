namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record ParsedIcsCalendar(
    string UpstreamTitle,
    string Description,
    string TimeZone,
    IReadOnlyList<PluginCalendarEventDraft> Events
);
