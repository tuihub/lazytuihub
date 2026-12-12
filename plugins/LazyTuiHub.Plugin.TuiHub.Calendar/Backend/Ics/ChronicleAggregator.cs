namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal static class ChronicleAggregator
{
    private const int DefaultHighlightLimit = 200;
    private const int MaxHighlightLimit = 1000;

    public static ChronicleSummaryResult Summarize(
        IReadOnlyDictionary<string, CalendarRecord> calendarsById,
        IReadOnlyList<CalendarEventRecord> events,
        OccurrenceQueryOptions options,
        int highlightLimit = 0
    )
    {
        var expanded = OccurrenceExpander.Expand(calendarsById, events, options);
        var viewerZone = CalendarSemantics.ResolveTimeZoneStrict(options.ViewerTimeZone);
        var windowFirstDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(options.RangeStart.UtcDateTime, viewerZone)
        );
        var windowLastInstant = TimeZoneInfo.ConvertTimeFromUtc(options.RangeEnd.AddTicks(-1).UtcDateTime, viewerZone);
        var windowLastDate = DateOnly.FromDateTime(windowLastInstant);

        var buckets = new SortedDictionary<DateOnly, BucketState>();
        int scheduleTotal = 0,
            recordTotal = 0,
            milestoneTotal = 0;
        int lowCount = 0,
            normalCount = 0,
            highCount = 0,
            landmarkCount = 0;

        foreach (var occ in expanded.Occurrences)
        {
            switch (occ.Event.SemanticKind)
            {
                case CalendarEventKind.Record:
                    recordTotal++;
                    break;
                case CalendarEventKind.Milestone:
                    milestoneTotal++;
                    break;
                default:
                    scheduleTotal++;
                    break;
            }

            switch (occ.Event.Importance)
            {
                case CalendarEventImportance.Low:
                    lowCount++;
                    break;
                case CalendarEventImportance.Normal:
                    normalCount++;
                    break;
                case CalendarEventImportance.High:
                    highCount++;
                    break;
                case CalendarEventImportance.Landmark:
                    landmarkCount++;
                    break;
            }

            var firstDay = occ.StartDate < windowFirstDate ? windowFirstDate : occ.StartDate;
            var inclusiveEnd = occ.EndDate > occ.StartDate ? occ.EndDate.AddDays(-1) : occ.StartDate;
            var lastDay = inclusiveEnd > windowLastDate ? windowLastDate : inclusiveEnd;

            for (var day = firstDay; day <= lastDay; day = day.AddDays(1))
            {
                if (!buckets.TryGetValue(day, out var state))
                {
                    state = new BucketState();
                    buckets[day] = state;
                }
                state.Add(occ.Event.SemanticKind, occ.Event.Importance);
            }
        }

        var limit = highlightLimit <= 0 ? DefaultHighlightLimit : Math.Min(highlightLimit, MaxHighlightLimit);
        var highlights = expanded
            .Occurrences.Where(occ =>
                occ.Event.SemanticKind is CalendarEventKind.Milestone or CalendarEventKind.Record
                || occ.Event.Importance is CalendarEventImportance.High or CalendarEventImportance.Landmark
            )
            .OrderByDescending(occ => occ.StartTime)
            .ThenByDescending(occ => occ.Event.Importance)
            .ThenBy(occ => occ.Event.Summary, StringComparer.Ordinal)
            .Take(limit)
            .ToArray();

        var daySummaries = buckets
            .Select(pair => new ChronicleDaySummary(
                pair.Key,
                pair.Value.ScheduleCount,
                pair.Value.RecordCount,
                pair.Value.MilestoneCount,
                pair.Value.HighestImportance
            ))
            .ToArray();

        return new(
            DayBuckets: daySummaries,
            TotalCount: expanded.Occurrences.Count,
            ScheduleCount: scheduleTotal,
            RecordCount: recordTotal,
            MilestoneCount: milestoneTotal,
            LowCount: lowCount,
            NormalCount: normalCount,
            HighCount: highCount,
            LandmarkCount: landmarkCount,
            Highlights: highlights,
            Truncated: expanded.Truncated
        );
    }

    private sealed class BucketState
    {
        public int ScheduleCount { get; private set; }
        public int RecordCount { get; private set; }
        public int MilestoneCount { get; private set; }
        public CalendarEventImportance HighestImportance { get; private set; } = CalendarEventImportance.Unspecified;

        public void Add(CalendarEventKind kind, CalendarEventImportance importance)
        {
            switch (kind)
            {
                case CalendarEventKind.Record:
                    RecordCount++;
                    break;
                case CalendarEventKind.Milestone:
                    MilestoneCount++;
                    break;
                default:
                    ScheduleCount++;
                    break;
            }
            if (importance > HighestImportance)
                HighestImportance = importance;
        }
    }
}
