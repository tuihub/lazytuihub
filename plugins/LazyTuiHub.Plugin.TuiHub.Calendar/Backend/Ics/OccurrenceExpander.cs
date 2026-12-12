using System.Globalization;
using Ical.Net.DataTypes;
using IcalEvent = Ical.Net.CalendarComponents.CalendarEvent;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal static class OccurrenceExpander
{
    public const int MaxOccurrences = 5000;
    private const int SearchEndPaddingDays = 2;

    public static ExpansionResult Expand(
        IReadOnlyDictionary<string, CalendarRecord> calendarsById,
        IReadOnlyList<CalendarEventRecord> events,
        OccurrenceQueryOptions options
    )
    {
        if (options.RangeEnd <= options.RangeStart)
            throw CalendarException.InvalidArgument(
                "INVALID_TIME_RANGE",
                "range_end_time must be strictly after range_start_time."
            );

        var viewerZone = CalendarSemantics.ResolveTimeZoneStrict(options.ViewerTimeZone);
        var overrideKeysByCalendarUid = BuildOverrideIndex(events);
        var results = new List<ExpandedOccurrence>();
        var truncated = false;

        foreach (var ev in events)
        {
            if (!calendarsById.TryGetValue(ev.CalendarId, out var calendar))
                continue;
            if (!MatchesEventFilter(ev, options))
                continue;

            var overrides =
                string.IsNullOrEmpty(ev.RecurrenceId)
                && overrideKeysByCalendarUid.TryGetValue((ev.CalendarId, ev.IcalUid), out var set)
                    ? set
                    : null;

            foreach (
                var occurrence in ExpandEvent(calendar, ev, options.RangeStart, options.RangeEnd, viewerZone, overrides)
            )
            {
                if (results.Count >= MaxOccurrences)
                {
                    truncated = true;
                    break;
                }
                results.Add(occurrence);
            }
            if (truncated)
                break;
        }

        results.Sort(CompareOccurrences);
        return new(results, truncated);
    }

    private static Dictionary<(string CalendarId, string IcalUid), HashSet<string>> BuildOverrideIndex(
        IReadOnlyList<CalendarEventRecord> events
    )
    {
        var index = new Dictionary<(string, string), HashSet<string>>();
        foreach (var ev in events.Where(e => !string.IsNullOrEmpty(e.RecurrenceId)))
        {
            var key = (ev.CalendarId, ev.IcalUid);
            if (!index.TryGetValue(key, out var set))
            {
                set = new(StringComparer.Ordinal);
                index[key] = set;
            }
            set.Add(ev.RecurrenceId);
        }
        return index;
    }

    private static bool MatchesEventFilter(CalendarEventRecord ev, OccurrenceQueryOptions options)
    {
        if (options.SemanticKinds.Count > 0 && !options.SemanticKinds.Contains(ev.SemanticKind))
            return false;
        if (options.MinImportance != CalendarEventImportance.Unspecified && ev.Importance < options.MinImportance)
            return false;
        if (!string.IsNullOrWhiteSpace(options.Query))
        {
            var term = options.Query.Trim();
            var matches =
                ev.Summary.Contains(term, StringComparison.OrdinalIgnoreCase)
                || ev.Description.Contains(term, StringComparison.OrdinalIgnoreCase)
                || ev.Location.Contains(term, StringComparison.OrdinalIgnoreCase)
                || ev.Categories.Any(c => c.Contains(term, StringComparison.OrdinalIgnoreCase));
            if (!matches)
                return false;
        }
        return true;
    }

    private static IEnumerable<ExpandedOccurrence> ExpandEvent(
        CalendarRecord calendar,
        CalendarEventRecord ev,
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd,
        TimeZoneInfo viewerZone,
        HashSet<string>? overrides
    )
    {
        if (string.IsNullOrEmpty(ev.RecurrenceRule))
        {
            if (TryExpandSingle(calendar, ev, rangeStart, rangeEnd, viewerZone) is { } single)
                yield return single;
            yield break;
        }

        if (ev.AllDay)
        {
            foreach (var item in ExpandRecurringAllDay(calendar, ev, rangeStart, rangeEnd, viewerZone, overrides))
                yield return item;
            yield break;
        }

        foreach (var item in ExpandRecurringTimed(calendar, ev, rangeStart, rangeEnd, viewerZone, overrides))
            yield return item;
    }

    private static ExpandedOccurrence? TryExpandSingle(
        CalendarRecord calendar,
        CalendarEventRecord ev,
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd,
        TimeZoneInfo viewerZone
    )
    {
        if (ev.AllDay && ev.StartDate is { } startDate)
        {
            var endDate = ev.EndDate ?? startDate.AddDays(1);
            var startInstant = CalendarSemantics.LocalDateStartToUtc(startDate, viewerZone);
            var endInstant = CalendarSemantics.LocalDateStartToUtc(endDate, viewerZone);
            if (!Overlaps(startInstant, endInstant, rangeStart, rangeEnd))
                return null;
            return new(calendar, ev, startInstant, endInstant, startDate, endDate, Recurring: false);
        }

        if (ev.StartTime is not { } startTime)
            return null;
        var endTime = ev.EndTime ?? startTime;
        if (!Overlaps(startTime, endTime, rangeStart, rangeEnd))
            return null;
        var (localStart, localEnd) = ResolveViewerDates(startTime, endTime, viewerZone);
        return new(calendar, ev, startTime, endTime, localStart, localEnd, Recurring: false);
    }

    private static IEnumerable<ExpandedOccurrence> ExpandRecurringAllDay(
        CalendarRecord calendar,
        CalendarEventRecord ev,
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd,
        TimeZoneInfo viewerZone,
        HashSet<string>? overrides
    )
    {
        if (ev.StartDate is not { } baseStartDate)
            yield break;
        var baseEndDate = ev.EndDate ?? baseStartDate.AddDays(1);
        var spanDays = Math.Max(1, baseEndDate.DayNumber - baseStartDate.DayNumber);

        var icalEvent = new IcalEvent
        {
            Uid = ev.IcalUid,
            Start = new CalDateTime(baseStartDate),
            End = new CalDateTime(baseEndDate),
            RecurrenceRule = new RecurrenceRule(ev.RecurrenceRule),
        };
        var excludedDates = new HashSet<DateOnly>();
        foreach (var ex in ev.ExceptionTimes)
        {
            var date = DateOnly.FromDateTime(ex.UtcDateTime);
            excludedDates.Add(date);
            icalEvent.ExceptionDates.Add(new CalDateTime(date));
        }

        var viewerRangeStartDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(rangeStart.UtcDateTime, viewerZone)
        );
        var viewerRangeEndDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(rangeEnd.UtcDateTime, viewerZone)
        );
        var searchStart = new CalDateTime(viewerRangeStartDate.AddDays(-(spanDays + 1)));
        var searchLimitDate = viewerRangeEndDate.AddDays(SearchEndPaddingDays);

        var produced = 0;
        foreach (var occurrence in icalEvent.GetOccurrences(searchStart))
        {
            var occStartDate = occurrence.Period.StartTime.Date;
            if (occStartDate > searchLimitDate)
                break;
            if (excludedDates.Contains(occStartDate))
                continue;
            var recKey = CalendarSemantics.FormatIsoDate(occStartDate);
            if (overrides is not null && overrides.Contains(recKey))
                continue;

            var occEndDate = occStartDate.AddDays(spanDays);
            var startInstant = CalendarSemantics.LocalDateStartToUtc(occStartDate, viewerZone);
            var endInstant = CalendarSemantics.LocalDateStartToUtc(occEndDate, viewerZone);
            if (!Overlaps(startInstant, endInstant, rangeStart, rangeEnd))
                continue;

            yield return new(calendar, ev, startInstant, endInstant, occStartDate, occEndDate, Recurring: true);
            produced++;
            if (produced > MaxOccurrences)
                yield break;
        }
    }

    private static IEnumerable<ExpandedOccurrence> ExpandRecurringTimed(
        CalendarRecord calendar,
        CalendarEventRecord ev,
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd,
        TimeZoneInfo viewerZone,
        HashSet<string>? overrides
    )
    {
        if (ev.StartTime is not { } baseStart)
            yield break;
        var baseEnd = ev.EndTime ?? baseStart;
        var duration = baseEnd > baseStart ? baseEnd - baseStart : TimeSpan.Zero;

        var icalEvent = new IcalEvent
        {
            Uid = ev.IcalUid,
            Start = IcsCodec.ToCalDateTime(baseStart, ev.TimeZone),
            End = IcsCodec.ToCalDateTime(baseEnd, ev.TimeZone),
            RecurrenceRule = new RecurrenceRule(ev.RecurrenceRule),
        };

        var excludedInstants = new HashSet<long>();
        foreach (var ex in ev.ExceptionTimes)
        {
            var utc = ex.ToUniversalTime();
            excludedInstants.Add(utc.ToUnixTimeSeconds());
            icalEvent.ExceptionDates.Add(IcsCodec.ToCalDateTime(utc, ev.TimeZone));
        }

        var lookbackStart = rangeStart - duration - TimeSpan.FromDays(1);
        var searchStart = new CalDateTime(lookbackStart.UtcDateTime, CalDateTime.UtcTzId, true);
        var searchLimit = rangeEnd.AddDays(1);

        var produced = 0;
        foreach (var occurrence in icalEvent.GetOccurrences(searchStart))
        {
            var occStart = IcsCodec.ToUtcOffset(occurrence.Period.StartTime, ev.TimeZone);
            if (occStart > searchLimit)
                break;
            if (excludedInstants.Contains(occStart.ToUnixTimeSeconds()))
                continue;

            var recKey = occStart.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
            if (overrides is not null && overrides.Contains(recKey))
                continue;

            var occEnd = occStart + duration;
            if (!Overlaps(occStart, occEnd, rangeStart, rangeEnd))
                continue;

            var (localStart, localEnd) = ResolveViewerDates(occStart, occEnd, viewerZone);
            yield return new(calendar, ev, occStart, occEnd, localStart, localEnd, Recurring: true);
            produced++;
            if (produced > MaxOccurrences)
                yield break;
        }
    }

    private static bool Overlaps(
        DateTimeOffset start,
        DateTimeOffset end,
        DateTimeOffset rangeStart,
        DateTimeOffset rangeEnd
    )
    {
        if (end == start)
            return start >= rangeStart && start < rangeEnd;
        return start < rangeEnd && end > rangeStart;
    }

    private static (DateOnly StartDate, DateOnly EndDate) ResolveViewerDates(
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        TimeZoneInfo viewerZone
    )
    {
        var localStart = TimeZoneInfo.ConvertTimeFromUtc(startUtc.UtcDateTime, viewerZone);
        var startDate = DateOnly.FromDateTime(localStart);
        if (endUtc <= startUtc)
            return (startDate, startDate.AddDays(1));
        var localEnd = TimeZoneInfo.ConvertTimeFromUtc(endUtc.UtcDateTime, viewerZone);
        var endDate = DateOnly.FromDateTime(localEnd);
        if (localEnd.TimeOfDay != TimeSpan.Zero || endDate <= startDate)
            endDate = endDate.AddDays(1);
        return (startDate, endDate);
    }

    private static int CompareOccurrences(ExpandedOccurrence left, ExpandedOccurrence right)
    {
        var cmp = left.StartTime.CompareTo(right.StartTime);
        if (cmp != 0)
            return cmp;
        cmp = left.EndTime.CompareTo(right.EndTime);
        if (cmp != 0)
            return cmp;
        cmp = string.Compare(left.Event.Summary, right.Event.Summary, StringComparison.Ordinal);
        if (cmp != 0)
            return cmp;
        return string.Compare(left.Event.Id, right.Event.Id, StringComparison.Ordinal);
    }
}
