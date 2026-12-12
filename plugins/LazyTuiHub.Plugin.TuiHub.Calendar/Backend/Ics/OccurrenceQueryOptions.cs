namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record OccurrenceQueryOptions(
    DateTimeOffset RangeStart,
    DateTimeOffset RangeEnd,
    string ViewerTimeZone,
    IReadOnlySet<CalendarEventKind> SemanticKinds,
    CalendarEventImportance MinImportance,
    string Query
);
