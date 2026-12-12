namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record ChronicleSummaryResult(
    IReadOnlyList<ChronicleDaySummary> DayBuckets,
    int TotalCount,
    int ScheduleCount,
    int RecordCount,
    int MilestoneCount,
    int LowCount,
    int NormalCount,
    int HighCount,
    int LandmarkCount,
    IReadOnlyList<ExpandedOccurrence> Highlights,
    bool Truncated
);
