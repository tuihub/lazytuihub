namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record CalDavDiscoveryResult(string CalendarHomeUri, IReadOnlyList<CalDavDiscoveredCalendar> Calendars);
