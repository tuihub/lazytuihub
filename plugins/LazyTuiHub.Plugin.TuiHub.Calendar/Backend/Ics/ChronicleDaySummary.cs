namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record ChronicleDaySummary(
    DateOnly Date,
    int ScheduleCount,
    int RecordCount,
    int MilestoneCount,
    CalendarEventImportance HighestImportance
);
