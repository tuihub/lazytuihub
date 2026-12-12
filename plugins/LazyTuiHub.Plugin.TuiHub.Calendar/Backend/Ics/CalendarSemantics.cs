using System.Globalization;
using Ical.Net.DataTypes;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal static class CalendarSemantics
{
    public const int MinPriority = 0;
    public const int MaxPriority = 9;
    private const int LandmarkPriority = 1;
    private const int HighPriorityMin = 2;
    private const int HighPriorityCanonical = 3;
    private const int HighPriorityMax = 4;
    private const int NormalPriorityMin = 5;
    private const int NormalPriorityMax = 6;
    private const int LowPriorityMin = 7;
    private const int RgbaHexLength = 9;
    private const int RgbHexLength = 7;
    private const int MaxDstGapMinutes = 180;
    private const int RequestUuidVersion = 4;
    private const int MinimumRequestUuidVariant = 8;
    private const int MaximumRequestUuidVariant = 11;
    private const string InvalidTimeRangeReason = "INVALID_TIME_RANGE";

    public static (CalendarEventImportance Importance, int Priority) NormalizeImportanceAndPriority(
        CalendarEventImportance importance,
        int priority
    )
    {
        if (priority is < MinPriority or > MaxPriority)
            throw CalendarException.InvalidArgument("INVALID_PRIORITY", "RFC 5545 priority must be between 0 and 9.");

        if (importance != CalendarEventImportance.Unspecified && priority == MinPriority)
            return (importance, CanonicalPriority(importance));

        if (importance == CalendarEventImportance.Unspecified && priority is >= LandmarkPriority and <= MaxPriority)
            return (ImportanceFromPriority(priority), priority);

        return (importance, priority);
    }

    public static int CanonicalPriority(CalendarEventImportance importance) =>
        importance switch
        {
            CalendarEventImportance.Landmark => LandmarkPriority,
            CalendarEventImportance.High => HighPriorityCanonical,
            CalendarEventImportance.Normal => NormalPriorityMin,
            CalendarEventImportance.Low => LowPriorityMin,
            _ => MinPriority,
        };

    public static CalendarEventImportance ImportanceFromPriority(int priority) =>
        priority switch
        {
            LandmarkPriority => CalendarEventImportance.Landmark,
            >= HighPriorityMin and <= HighPriorityMax => CalendarEventImportance.High,
            >= NormalPriorityMin and <= NormalPriorityMax => CalendarEventImportance.Normal,
            >= LowPriorityMin and <= MaxPriority => CalendarEventImportance.Low,
            _ => CalendarEventImportance.Unspecified,
        };

    public static Uri NormalizeSubscriptionUri(string? raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;
        if (trimmed.StartsWith("webcals://", StringComparison.OrdinalIgnoreCase))
            trimmed = "https://" + trimmed["webcals://".Length..];
        else if (trimmed.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase))
            trimmed = "https://" + trimmed["webcal://".Length..];

        if (
            !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || string.IsNullOrWhiteSpace(uri.Host)
        )
            throw CalendarException.InvalidArgument(
                "INVALID_SUBSCRIPTION_URI",
                "Provide an absolute http://, https://, webcal://, or webcals:// calendar URI."
            );
        return uri;
    }

    public static Uri NormalizeCalDavUri(string? raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;
        if (
            !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || string.IsNullOrWhiteSpace(uri.Host)
        )
            throw CalendarException.InvalidArgument(
                "INVALID_CALDAV_URI",
                "Provide an absolute http:// or https:// CalDAV server URI."
            );
        return uri;
    }

    public static string NormalizeColor(string? raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;
        if (trimmed.Length == RgbaHexLength && trimmed[0] == '#' && IsHex(trimmed.AsSpan(1)))
            return trimmed[..RgbHexLength];
        return trimmed;
    }

    public static string ValidateRecurrenceRule(string? raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            return string.Empty;
        if (trimmed.StartsWith("RRULE:", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed["RRULE:".Length..].Trim();
        if (!trimmed.Contains("FREQ=", StringComparison.OrdinalIgnoreCase))
            throw CalendarException.InvalidArgument(
                "INVALID_RECURRENCE_RULE",
                $"Invalid RFC 5545 RRULE '{trimmed}': missing FREQ component."
            );
        try
        {
            var rule = new RecurrenceRule(trimmed);
            if (!Enum.IsDefined(rule.Frequency))
                throw new FormatException("Recurrence rule must specify a valid FREQ component.");
            return rule.ToString() ?? trimmed;
        }
        catch (Exception error)
        {
            throw CalendarException.InvalidArgument(
                "INVALID_RECURRENCE_RULE",
                $"Invalid RFC 5545 RRULE '{trimmed}': {error.Message}",
                error
            );
        }
    }

    public static TimeZoneInfo ResolveTimeZoneStrict(string? timeZoneId)
    {
        var trimmed = timeZoneId?.Trim() ?? string.Empty;
        if (trimmed.Length == 0 || trimmed.Equals("UTC", StringComparison.OrdinalIgnoreCase))
            return TimeZoneInfo.Utc;
        if (TryResolveTimeZone(trimmed, out var zone))
            return zone;
        throw CalendarException.InvalidArgument("INVALID_TIME_ZONE", $"Unknown time zone identifier '{trimmed}'.");
    }

    public static TimeZoneInfo ResolveTimeZoneOrUtc(string? timeZoneId)
    {
        var trimmed = timeZoneId?.Trim() ?? string.Empty;
        if (trimmed.Length == 0 || trimmed.Equals("UTC", StringComparison.OrdinalIgnoreCase))
            return TimeZoneInfo.Utc;
        return TryResolveTimeZone(trimmed, out var zone) ? zone : TimeZoneInfo.Utc;
    }

    public static string NormalizeTimeZoneId(string? timeZoneId)
    {
        var trimmed = timeZoneId?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            return "UTC";
        _ = ResolveTimeZoneStrict(trimmed);
        return trimmed;
    }

    public static string NormalizeRequestId(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        if (
            !Guid.TryParseExact(value, "D", out var id)
            || id.Version != RequestUuidVersion
            || id.Variant is < MinimumRequestUuidVariant or > MaximumRequestUuidVariant
        )
            throw CalendarException.InvalidArgument("INVALID_REQUEST_ID", "The request ID must be a UUID version 4.");
        return id.ToString("D");
    }

    public static string NormalizeOptionalUuid(string? value, string reason, string label)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        if (!Guid.TryParseExact(value, "D", out var id) || !value.Equals(id.ToString("D"), StringComparison.Ordinal))
            throw CalendarException.InvalidArgument(reason, $"The {label} must be a lowercase, hyphenated UUID.");
        return value;
    }

    public static (
        bool AllDay,
        DateTimeOffset? StartTime,
        DateTimeOffset? EndTime,
        DateOnly? StartDate,
        DateOnly? EndDate
    ) NormalizeEventBounds(
        bool allDay,
        DateTimeOffset? startTime,
        DateTimeOffset? endTime,
        DateOnly? startDate,
        DateOnly? endDate
    )
    {
        if (allDay)
        {
            if (startDate is not { } start)
                throw CalendarException.InvalidArgument(
                    InvalidTimeRangeReason,
                    "All-day events must specify start_date."
                );
            var end = endDate ?? start.AddDays(1);
            if (end <= start)
                throw CalendarException.InvalidArgument(
                    InvalidTimeRangeReason,
                    "All-day event end_date must be strictly after start_date."
                );
            return (true, null, null, start, end);
        }

        if (startTime is not { } startInstant)
            throw CalendarException.InvalidArgument(InvalidTimeRangeReason, "Timed events must specify start_time.");
        var endInstant = endTime ?? startInstant;
        if (endInstant < startInstant)
            throw CalendarException.InvalidArgument(
                InvalidTimeRangeReason,
                "Timed event end_time must not precede start_time."
            );
        return (false, startInstant.ToUniversalTime(), endInstant.ToUniversalTime(), null, null);
    }

    public static DateTimeOffset LocalDateStartToUtc(DateOnly date, TimeZoneInfo zone)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(localMidnight))
        {
            for (var minute = 1; minute <= MaxDstGapMinutes; minute++)
            {
                var probe = localMidnight.AddMinutes(minute);
                if (!zone.IsInvalidTime(probe))
                {
                    localMidnight = probe;
                    break;
                }
            }
        }
        var offset = zone.GetUtcOffset(localMidnight);
        return new DateTimeOffset(localMidnight, offset).ToUniversalTime();
    }

    public static string SanitizeFilename(string title)
    {
        var raw = string.IsNullOrWhiteSpace(title) ? "calendar" : title.Trim();
        var chars = raw.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray();
        var collapsed = new string(chars).Trim('_');
        return string.IsNullOrEmpty(collapsed) ? "calendar.ics" : $"{collapsed}.ics";
    }

    private static bool TryResolveTimeZone(string id, out TimeZoneInfo zone)
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var direct))
        {
            zone = direct;
            return true;
        }
        if (
            TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var windowsId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(windowsId, out var fromWindows)
        )
        {
            zone = fromWindows;
            return true;
        }
        if (
            TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out var ianaId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(ianaId, out var fromIana)
        )
        {
            zone = fromIana;
            return true;
        }
        zone = TimeZoneInfo.Utc;
        return false;
    }

    private static bool IsHex(ReadOnlySpan<char> span)
    {
        foreach (var ch in span)
        {
            if (!Uri.IsHexDigit(ch))
                return false;
        }
        return true;
    }

    public static string FormatIsoDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static DateOnly ParseIsoDate(string value) =>
        DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
