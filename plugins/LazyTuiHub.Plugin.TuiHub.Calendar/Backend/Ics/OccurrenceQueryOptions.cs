namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record OccurrenceQueryOptions(
    DateTimeOffset RangeStart,
    DateTimeOffset RangeEnd,
    string ViewerTimeZone,
    string Query
);
