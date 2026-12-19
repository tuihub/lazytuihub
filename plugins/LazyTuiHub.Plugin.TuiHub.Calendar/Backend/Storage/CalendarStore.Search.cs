using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed partial class CalendarStore
{
    private const int SearchCalendarScanLimit = 500;

    public IReadOnlyList<PluginSearchHit> SearchWorkspaceHits(string query, int limit)
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0 || limit <= 0 || db.ReadableChildren(CalendarsResource) is { Length: 0 })
            return [];

        var calendars = ListCalendars(new(Count: SearchCalendarScanLimit));
        if (calendars.Count == 0)
            return [];

        var calendarsById = calendars.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var hits = new List<PluginSearchHit>(limit);
        AppendEventHits(hits, calendarsById, trimmed, limit);
        if (hits.Count < limit)
            AppendCalendarHits(hits, calendars, trimmed, limit - hits.Count);
        return hits;
    }

    private void AppendEventHits(
        List<PluginSearchHit> hits,
        Dictionary<string, CalendarRecord> calendarsById,
        string query,
        int maxCount
    )
    {
        var events = ListEventsForCalendars(calendarsById.Keys)
            .Where(item => MatchesEvent(item, query))
            .OrderByDescending(item => item.Summary.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(item =>
                item.StartTime
                ?? (
                    item.StartDate is { } d
                        ? new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
                        : DateTimeOffset.MinValue
                )
            )
            .Take(maxCount);

        foreach (var item in events)
        {
            var cal = calendarsById[item.CalendarId];
            var calTitle = ResolveCalendarTitle(cal);
            var dateKey = ResolveAnchorDateKey(item);
            var target =
                ResourceUri.InSpace(
                    PluginProject.Id,
                    db.CurrentSpace,
                    CalendarsResource,
                    item.CalendarId,
                    "events",
                    item.Id
                ) + $"?date={Uri.EscapeDataString(dateKey)}";
            var subtitleParts = new List<string> { dateKey };
            if (!string.IsNullOrWhiteSpace(calTitle))
                subtitleParts.Add(calTitle);
            if (!string.IsNullOrWhiteSpace(item.Location))
                subtitleParts.Add(item.Location);
            hits.Add(new("event", item.Summary, target, string.Join(" · ", subtitleParts)));
        }
    }

    private void AppendCalendarHits(
        List<PluginSearchHit> hits,
        IReadOnlyList<CalendarRecord> calendars,
        string query,
        int remaining
    )
    {
        foreach (
            var cal in calendars
                .Where(item =>
                    ResolveCalendarTitle(item).Contains(query, StringComparison.OrdinalIgnoreCase)
                    || item.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
                )
                .Take(remaining)
        )
        {
            var title = ResolveCalendarTitle(cal);
            hits.Add(
                new(
                    "calendar",
                    title,
                    db.ResourceUriFor(CalendarsResource, cal.Id),
                    string.IsNullOrWhiteSpace(cal.Description) ? null : cal.Description
                )
            );
        }
    }

    private static bool MatchesEvent(CalendarEventRecord item, string query) =>
        item.Summary.Contains(query, StringComparison.OrdinalIgnoreCase)
        || item.Location.Contains(query, StringComparison.OrdinalIgnoreCase)
        || item.Description.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static string ResolveCalendarTitle(CalendarRecord calendar)
    {
        if (!string.IsNullOrWhiteSpace(calendar.UserTitleOverride))
            return calendar.UserTitleOverride;
        if (!string.IsNullOrWhiteSpace(calendar.UpstreamTitle))
            return calendar.UpstreamTitle;
        return calendar.Id;
    }

    private static string ResolveAnchorDateKey(CalendarEventRecord item)
    {
        if (item.AllDay && item.StartDate is { } startDate)
            return CalendarSemantics.FormatIsoDate(startDate);
        if (item.StartTime is { } startTime)
        {
            var zone = ResolveEventTimeZone(item.TimeZone);
            var local = TimeZoneInfo.ConvertTime(startTime, zone);
            return CalendarSemantics.FormatIsoDate(DateOnly.FromDateTime(local.DateTime));
        }
        return CalendarSemantics.FormatIsoDate(DateOnly.FromDateTime(DateTime.UtcNow));
    }

    private static TimeZoneInfo ResolveEventTimeZone(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return TimeZoneInfo.Utc;
        if (TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var direct))
            return direct;
        if (
            TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(windowsId, out var fromWindows)
        )
            return fromWindows;
        return TimeZoneInfo.Utc;
    }
}
