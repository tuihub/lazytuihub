using System.Globalization;
using System.Text;
using Ical.Net;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using IcalCalendar = Ical.Net.Calendar;
using IcalEvent = Ical.Net.CalendarComponents.CalendarEvent;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal static class IcsCodec
{
    public const int MaxPayloadBytes = 8 * 1024 * 1024;
    private const string ProductId = "-//TuiHub//LazyTuiHub Calendar//EN";
    private const string PropKind = "X-LAZYTUIHUB-KIND";
    private const string PropImportance = "X-LAZYTUIHUB-IMPORTANCE";
    private const string PropBadge = "X-LAZYTUIHUB-BADGE";
    private const string PropPlugin = "X-LAZYTUIHUB-PLUGIN";
    private const string PropTargetType = "X-LAZYTUIHUB-TARGET-TYPE";
    private const string PropTargetKey = "X-LAZYTUIHUB-TARGET-KEY";
    private const string PropTargetRoute = "X-LAZYTUIHUB-TARGET-ROUTE";
    private const string PropAttrPrefix = "X-LAZYTUIHUB-ATTR-";
    private const string ParamAttrKey = "X-KEY";
    private const string InvalidIcsReason = "INVALID_ICS_CONTENT";
    private const string PayloadTooLargeReason = "ICS_PAYLOAD_TOO_LARGE";

    public static ParsedIcsCalendar Parse(ReadOnlySpan<byte> utf8Payload, string fallbackTimeZone = "UTC")
    {
        if (utf8Payload.Length > MaxPayloadBytes)
            throw CalendarException.InvalidArgument(
                PayloadTooLargeReason,
                $"iCalendar payload exceeds the {MaxPayloadBytes} byte limit."
            );
        var text = Encoding.UTF8.GetString(utf8Payload);
        return Parse(text, fallbackTimeZone, checkedBytes: true);
    }

    public static ParsedIcsCalendar Parse(string icsContent, string fallbackTimeZone = "UTC") =>
        Parse(icsContent, fallbackTimeZone, checkedBytes: false);

    private static ParsedIcsCalendar Parse(string icsContent, string fallbackTimeZone, bool checkedBytes)
    {
        if (string.IsNullOrWhiteSpace(icsContent))
            throw CalendarException.InvalidArgument(InvalidIcsReason, "Provide non-empty RFC 5545 .ics content.");
        if (!checkedBytes && Encoding.UTF8.GetByteCount(icsContent) > MaxPayloadBytes)
            throw CalendarException.InvalidArgument(
                PayloadTooLargeReason,
                $"iCalendar payload exceeds the {MaxPayloadBytes} byte limit."
            );
        if (
            !icsContent.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase)
            || !icsContent.Contains("END:VCALENDAR", StringComparison.OrdinalIgnoreCase)
        )
            throw CalendarException.InvalidArgument(
                InvalidIcsReason,
                "The payload is not a valid RFC 5545 VCALENDAR document."
            );

        IcalCalendar calendar;
        try
        {
            calendar = IcalCalendar.Load(icsContent)
                ?? throw new FormatException("Parsed calendar document was empty.");
        }
        catch (Exception error) when (error is not CalendarException)
        {
            throw CalendarException.InvalidArgument(
                InvalidIcsReason,
                $"Failed to parse RFC 5545 .ics content: {error.Message}",
                error
            );
        }

        var upstreamTitle = ReadProperty(calendar, "X-WR-CALNAME");
        var description = ReadProperty(calendar, "X-WR-CALDESC");
        var calendarTimeZone = ResolveCalendarTimeZone(ReadProperty(calendar, "X-WR-TIMEZONE"), fallbackTimeZone);

        var events = calendar
            .Events.Where(ev => ev.DtStart is not null)
            .Select(ev => ParseEvent(ev, calendarTimeZone))
            .ToArray();

        return new(upstreamTitle, description, calendarTimeZone, events);
    }

    public static string SerializeCalendar(CalendarRecord calendar, IReadOnlyList<CalendarEventRecord> events)
    {
        var ical = CreateCalendarShell();
        if (!string.IsNullOrWhiteSpace(calendar.ResolvedTitle))
            ical.AddProperty("X-WR-CALNAME", calendar.ResolvedTitle);
        if (!string.IsNullOrWhiteSpace(calendar.Description))
            ical.AddProperty("X-WR-CALDESC", calendar.Description);
        if (!string.IsNullOrWhiteSpace(calendar.TimeZone))
            ical.AddProperty("X-WR-TIMEZONE", calendar.TimeZone);

        foreach (var record in events)
            ical.Events.Add(BuildIcalEvent(record));

        return new CalendarSerializer(ical).SerializeToString() ?? string.Empty;
    }

    public static string SerializeSingleEvent(CalendarEventRecord record)
    {
        var ical = CreateCalendarShell();
        ical.Events.Add(BuildIcalEvent(record));
        return new CalendarSerializer(ical).SerializeToString() ?? string.Empty;
    }

    private static IcalCalendar CreateCalendarShell() =>
        new()
        {
            ProductId = ProductId,
            Version = "2.0",
            Scale = "GREGORIAN",
        };

    private static PluginCalendarEventDraft ParseEvent(IcalEvent ev, string calendarTimeZone)
    {
        var dtStart = ev.DtStart!;
        var eventTimeZone = ResolveEventTimeZone(dtStart, calendarTimeZone);
        var (allDay, startTime, endTime, startDate, endDate) = ParseTiming(ev, dtStart, calendarTimeZone);

        var recurrenceRule = ev.RecurrenceRule?.ToString() ?? string.Empty;
        if (!string.IsNullOrEmpty(recurrenceRule))
            recurrenceRule = CalendarSemantics.ValidateRecurrenceRule(recurrenceRule);

        var exceptions = ev.ExceptionDates.GetAllDates().Select(ex => ToUtcOffset(ex, eventTimeZone)).ToArray();

        var rawPriority = Math.Clamp(ev.Priority, CalendarSemantics.MinPriority, CalendarSemantics.MaxPriority);
        var semanticKind = ParseSemanticKind(ReadProperty(ev, PropKind));
        var rawImportance = ParseImportance(ReadProperty(ev, PropImportance));
        var (importance, priority) = CalendarSemantics.NormalizeImportanceAndPriority(rawImportance, rawPriority);

        return new(
            Uid: string.IsNullOrWhiteSpace(ev.Uid) ? Guid.NewGuid().ToString("D") : ev.Uid.Trim(),
            Summary: string.IsNullOrWhiteSpace(ev.Summary) ? "(Untitled)" : ev.Summary.Trim(),
            AllDay: allDay,
            StartTime: startTime,
            EndTime: endTime,
            StartDate: startDate,
            EndDate: endDate,
            TimeZone: eventTimeZone,
            Description: ev.Description ?? string.Empty,
            Location: ev.Location ?? string.Empty,
            Uri: ev.Url?.OriginalString ?? string.Empty,
            RecurrenceRule: recurrenceRule,
            ExceptionTimes: exceptions,
            RecurrenceId: FormatRecurrenceId(ev.RecurrenceIdentifier, calendarTimeZone),
            Confirmation: ParseConfirmation(ev.Status),
            Categories: ev.Categories.Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToArray(),
            Priority: priority,
            SemanticKind: semanticKind,
            Importance: importance,
            Badge: ReadProperty(ev, PropBadge),
            Target: ParseTargetReference(ev),
            Attributes: ParseExtendedAttributes(ev),
            OwnerPluginId: ReadProperty(ev, PropPlugin)
        );
    }

    private static (
        bool AllDay,
        DateTimeOffset? StartTime,
        DateTimeOffset? EndTime,
        DateOnly? StartDate,
        DateOnly? EndDate
    ) ParseTiming(IcalEvent ev, CalDateTime dtStart, string calendarTimeZone)
    {
        if (!dtStart.HasTime)
        {
            var startDate = dtStart.Date;
            var endDate = ResolveAllDayEndDate(ev, startDate);
            return (true, null, null, startDate, endDate);
        }

        var startTime = ToUtcOffset(dtStart, calendarTimeZone);
        var endTime = ResolveTimedEnd(ev, dtStart, startTime, calendarTimeZone);
        return (false, startTime, endTime, null, null);
    }

    private static DateOnly ResolveAllDayEndDate(IcalEvent ev, DateOnly startDate)
    {
        if (ev.DtEnd is { } dtEnd)
            return dtEnd.Date > startDate ? dtEnd.Date : startDate.AddDays(1);
        if (ev.Duration is { Days: > 0 } dur)
            return startDate.AddDays(dur.Days.Value);
        return startDate.AddDays(1);
    }

    private static DateTimeOffset ResolveTimedEnd(
        IcalEvent ev,
        CalDateTime dtStart,
        DateTimeOffset startTime,
        string calendarTimeZone
    )
    {
        if (ev.DtEnd is { } dtEnd)
        {
            var parsedEnd = ToUtcOffset(dtEnd, calendarTimeZone);
            return parsedEnd >= startTime ? parsedEnd : startTime;
        }
        if (ev.Duration is { } dur)
        {
            var computed = ToUtcOffset(dtStart.Add(dur), calendarTimeZone);
            return computed >= startTime ? computed : startTime;
        }
        return startTime;
    }

    private static PluginEventTarget? ParseTargetReference(IcalEvent ev)
    {
        var targetType = ReadProperty(ev, PropTargetType);
        var targetKey = ReadProperty(ev, PropTargetKey);
        var targetRoute = ReadProperty(ev, PropTargetRoute);
        return
            !string.IsNullOrEmpty(targetType) || !string.IsNullOrEmpty(targetKey) || !string.IsNullOrEmpty(targetRoute)
            ? new(targetType, targetKey, targetRoute)
            : null;
    }

    private static Dictionary<string, string> ParseExtendedAttributes(IcalEvent ev)
    {
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (
            var property in ev.Properties.Where(p =>
                p.Name is not null && p.Name.StartsWith(PropAttrPrefix, StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            var key = property.Parameters.Get(ParamAttrKey);
            if (string.IsNullOrWhiteSpace(key))
                key = property.Name[PropAttrPrefix.Length..].ToLowerInvariant();
            if (!string.IsNullOrEmpty(key))
                attributes[key] = property.Value?.ToString() ?? string.Empty;
        }
        return attributes;
    }

    private static IcalEvent BuildIcalEvent(CalendarEventRecord record)
    {
        var ev = new IcalEvent
        {
            Uid = record.IcalUid,
            Summary = record.Summary,
            Status = FormatConfirmation(record.Confirmation),
            Priority = record.Priority,
            DtStamp = new CalDateTime(record.UpdatedAt.UtcDateTime, CalDateTime.UtcTzId, true),
        };

        ApplyStandardFields(ev, record);
        ApplyRecurrenceFields(ev, record);
        ApplyExtendedFields(ev, record);
        return ev;
    }

    private static void ApplyStandardFields(IcalEvent ev, CalendarEventRecord record)
    {
        if (!string.IsNullOrEmpty(record.Description))
            ev.Description = record.Description;
        if (!string.IsNullOrEmpty(record.Location))
            ev.Location = record.Location;
        if (!string.IsNullOrEmpty(record.Uri) && Uri.TryCreate(record.Uri, UriKind.Absolute, out var eventUri))
            ev.Url = eventUri;

        if (record.AllDay && record.StartDate is { } startDate)
        {
            ev.Start = new CalDateTime(startDate);
            ev.End = new CalDateTime(record.EndDate ?? startDate.AddDays(1));
        }
        else if (record.StartTime is { } startTime)
        {
            var endTime = record.EndTime ?? startTime;
            ev.Start = ToCalDateTime(startTime, record.TimeZone);
            ev.End = ToCalDateTime(endTime, record.TimeZone);
        }

        foreach (var category in record.Categories)
            ev.Categories.Add(category);
    }

    private static void ApplyRecurrenceFields(IcalEvent ev, CalendarEventRecord record)
    {
        if (!string.IsNullOrEmpty(record.RecurrenceId))
            ev.RecurrenceIdentifier = ParseRecurrenceIdToCalDateTime(record.RecurrenceId, record.AllDay);
        if (!string.IsNullOrEmpty(record.RecurrenceRule))
            ev.RecurrenceRule = new RecurrenceRule(record.RecurrenceRule);
        if (record.ExceptionTimes.Count > 0)
        {
            var list = record.ExceptionTimes.Select(ex =>
                record.AllDay
                    ? new CalDateTime(DateOnly.FromDateTime(ex.UtcDateTime))
                    : ToCalDateTime(ex, record.TimeZone)
            );
            ev.ExceptionDates.AddRange(list);
        }
    }

    private static void ApplyExtendedFields(IcalEvent ev, CalendarEventRecord record)
    {
        ev.AddProperty(PropKind, FormatSemanticKind(record.SemanticKind));
        if (record.Importance != CalendarEventImportance.Unspecified)
            ev.AddProperty(PropImportance, FormatImportance(record.Importance));
        if (!string.IsNullOrEmpty(record.Badge))
            ev.AddProperty(PropBadge, record.Badge);
        if (!string.IsNullOrEmpty(record.OwnerPluginId))
            ev.AddProperty(PropPlugin, record.OwnerPluginId);

        if (record.Target is { } target)
        {
            if (!string.IsNullOrEmpty(target.DataType))
                ev.AddProperty(PropTargetType, target.DataType);
            if (!string.IsNullOrEmpty(target.Key))
                ev.AddProperty(PropTargetKey, target.Key);
            if (!string.IsNullOrEmpty(target.RouteUri))
                ev.AddProperty(PropTargetRoute, target.RouteUri);
        }

        foreach (var (key, value) in record.Attributes.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var propName = PropAttrPrefix + SanitizeAttrPropertySuffix(key);
            var property = new CalendarProperty(propName, value);
            property.AddParameter(ParamAttrKey, key);
            ev.Properties.Add(property);
        }
    }

    internal static CalDateTime ToCalDateTime(DateTimeOffset utcTime, string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId) || timeZoneId.Equals("UTC", StringComparison.OrdinalIgnoreCase))
            return new CalDateTime(utcTime.UtcDateTime, CalDateTime.UtcTzId, true);
        var zone = CalendarSemantics.ResolveTimeZoneOrUtc(timeZoneId);
        if (zone.Equals(TimeZoneInfo.Utc))
            return new CalDateTime(utcTime.UtcDateTime, CalDateTime.UtcTzId, true);
        var local = TimeZoneInfo.ConvertTimeFromUtc(utcTime.UtcDateTime, zone);
        return new CalDateTime(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), timeZoneId, true);
    }

    internal static DateTimeOffset ToUtcOffset(CalDateTime value, string fallbackTimeZone)
    {
        if (!value.HasTime)
        {
            var zone = CalendarSemantics.ResolveTimeZoneOrUtc(fallbackTimeZone);
            return CalendarSemantics.LocalDateStartToUtc(value.Date, zone);
        }
        if (value.IsUtc || string.Equals(value.TzId, CalDateTime.UtcTzId, StringComparison.OrdinalIgnoreCase))
            return new DateTimeOffset(DateTime.SpecifyKind(value.AsUtc, DateTimeKind.Utc));
        if (!string.IsNullOrWhiteSpace(value.TzId))
        {
            try
            {
                return new DateTimeOffset(DateTime.SpecifyKind(value.AsUtc, DateTimeKind.Utc));
            }
            catch
            {
                var tz = CalendarSemantics.ResolveTimeZoneOrUtc(value.TzId);
                var unspec = DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified);
                return new DateTimeOffset(unspec, tz.GetUtcOffset(unspec)).ToUniversalTime();
            }
        }
        var fallback = CalendarSemantics.ResolveTimeZoneOrUtc(fallbackTimeZone);
        var floating = DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified);
        return new DateTimeOffset(floating, fallback.GetUtcOffset(floating)).ToUniversalTime();
    }

    private static string ResolveCalendarTimeZone(string rawTimeZone, string fallbackTimeZone)
    {
        if (!string.IsNullOrWhiteSpace(rawTimeZone))
            return rawTimeZone;
        return string.IsNullOrWhiteSpace(fallbackTimeZone) ? "UTC" : fallbackTimeZone;
    }

    private static string ResolveEventTimeZone(CalDateTime dtStart, string calendarTimeZone)
    {
        if (!string.IsNullOrWhiteSpace(dtStart.TzId))
            return dtStart.TzId;
        if (dtStart.IsUtc)
            return "UTC";
        return string.IsNullOrWhiteSpace(calendarTimeZone) ? "UTC" : calendarTimeZone;
    }

    private static string FormatRecurrenceId(RecurrenceIdentifier? recurrenceId, string fallbackTimeZone)
    {
        if (recurrenceId?.StartTime is not { } start)
            return string.Empty;
        if (!start.HasTime)
            return CalendarSemantics.FormatIsoDate(start.Date);
        return ToUtcOffset(start, fallbackTimeZone)
            .UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
    }

    private static RecurrenceIdentifier ParseRecurrenceIdToCalDateTime(string raw, bool allDay)
    {
        if (DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return new RecurrenceIdentifier(new CalDateTime(date));
        if (
            DateTime.TryParseExact(
                raw,
                "yyyyMMdd'T'HHmmss'Z'",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var utc
            )
        )
            return new RecurrenceIdentifier(new CalDateTime(utc, CalDateTime.UtcTzId, true));
        if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return allDay
                ? new RecurrenceIdentifier(new CalDateTime(DateOnly.FromDateTime(parsed.UtcDateTime)))
                : new RecurrenceIdentifier(new CalDateTime(parsed.UtcDateTime, CalDateTime.UtcTzId, true));
        }
        return new RecurrenceIdentifier(new CalDateTime(raw));
    }

    private static string ReadProperty(ICalendarPropertyListContainer container, string name) =>
        container.Properties.Get<string>(name)?.Trim() ?? string.Empty;

    private static CalendarEventConfirmation ParseConfirmation(string? status) =>
        status?.Trim().ToUpperInvariant() switch
        {
            "TENTATIVE" => CalendarEventConfirmation.Tentative,
            "CANCELLED" => CalendarEventConfirmation.Cancelled,
            _ => CalendarEventConfirmation.Confirmed,
        };

    private static string FormatConfirmation(CalendarEventConfirmation confirmation) =>
        confirmation switch
        {
            CalendarEventConfirmation.Tentative => "TENTATIVE",
            CalendarEventConfirmation.Cancelled => "CANCELLED",
            _ => "CONFIRMED",
        };

    private static CalendarEventKind ParseSemanticKind(string value) =>
        value.ToUpperInvariant() switch
        {
            "RECORD" => CalendarEventKind.Record,
            "MILESTONE" => CalendarEventKind.Milestone,
            _ => CalendarEventKind.Schedule,
        };

    private static string FormatSemanticKind(CalendarEventKind kind) =>
        kind switch
        {
            CalendarEventKind.Record => "RECORD",
            CalendarEventKind.Milestone => "MILESTONE",
            _ => "SCHEDULE",
        };

    private static CalendarEventImportance ParseImportance(string value) =>
        value.ToUpperInvariant() switch
        {
            "LOW" => CalendarEventImportance.Low,
            "NORMAL" => CalendarEventImportance.Normal,
            "HIGH" => CalendarEventImportance.High,
            "LANDMARK" => CalendarEventImportance.Landmark,
            _ => CalendarEventImportance.Unspecified,
        };

    private static string FormatImportance(CalendarEventImportance importance) =>
        importance switch
        {
            CalendarEventImportance.Low => "LOW",
            CalendarEventImportance.Normal => "NORMAL",
            CalendarEventImportance.High => "HIGH",
            CalendarEventImportance.Landmark => "LANDMARK",
            _ => string.Empty,
        };

    private static string SanitizeAttrPropertySuffix(string key)
    {
        var builder = new StringBuilder(key.Length);
        foreach (var ch in key)
            builder.Append(char.IsLetterOrDigit(ch) || ch == '-' ? char.ToUpperInvariant(ch) : '-');
        return builder.Length == 0 ? "VALUE" : builder.ToString();
    }
}
