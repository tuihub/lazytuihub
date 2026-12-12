namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record ExpandedOccurrence(
    CalendarRecord Calendar,
    CalendarEventRecord Event,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    DateOnly StartDate,
    DateOnly EndDate,
    bool Recurring
);
