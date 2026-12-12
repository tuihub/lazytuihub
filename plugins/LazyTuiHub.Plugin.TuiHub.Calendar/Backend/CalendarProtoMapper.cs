using Google.Protobuf.WellKnownTypes;
using Google.Type;
using LazyTuiHub.Api.Calendar.V1;
using ProtoCalendar = LazyTuiHub.Api.Calendar.V1.Calendar;
using ProtoEvent = LazyTuiHub.Api.Calendar.V1.CalendarEvent;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal static class CalendarProtoMapper
{
    public static ProtoCalendar ToProto(CalendarRecord record, CalendarStore store)
    {
        var canManage = store.CanManageCalendar(record.Id);
        var proto = new ProtoCalendar
        {
            Name = $"calendars/{record.Id}",
            SourceKind = record.SourceKind,
            DisplayName = record.ResolvedTitle,
            Description = record.Description,
            Color = record.Color,
            TimeZone = record.TimeZone,
            Visible = record.Visible,
            SubscriptionUri = record.SubscriptionUri,
            OwnerPluginId = record.OwnerPluginId,
            ExternalCalendarKey = record.ExternalCalendarKey,
            CaldavConnection = string.IsNullOrEmpty(record.CalDavConnectionId)
                ? string.Empty
                : $"calDavConnections/{record.CalDavConnectionId}",
            RemoteUri = record.RemoteUri,
            LastSyncError = record.LastSyncError,
            EventCount = record.EventCount,
            CanEditEvents = canManage && record.IsEditableByUser,
            CanManage = canManage,
        };
        if (record.LastSyncTime is { } syncTime)
            proto.LastSyncTime = Timestamp.FromDateTimeOffset(syncTime);
        if (string.IsNullOrWhiteSpace(record.UserTitleOverride))
        {
            foreach (var (locale, title) in record.LocalizedTitles)
                proto.LocalizedTitles[locale] = title;
        }
        return proto;
    }

    public static CalDavConnection ToProto(CalDavConnectionRecord record, CalendarStore store)
    {
        var proto = new CalDavConnection
        {
            Name = $"calDavConnections/{record.Id}",
            DisplayName = record.DisplayName,
            ServerUri = record.ServerUri,
            CalendarHomeUri = record.CalendarHomeUri,
            AuthMode = record.AuthMode,
            Username = record.Username,
            LastSyncError = record.LastSyncError,
            CalendarCount = record.CalendarCount,
            CanManage = store.CanManageConnection(record.Id),
        };
        if (record.LastSyncTime is { } syncTime)
            proto.LastSyncTime = Timestamp.FromDateTimeOffset(syncTime);
        return proto;
    }

    public static ProtoEvent ToProto(CalendarEventRecord record, bool readOnly)
    {
        var proto = new ProtoEvent
        {
            Name = $"calendars/{record.CalendarId}/events/{record.Id}",
            IcalUid = record.IcalUid,
            RecurrenceId = record.RecurrenceId,
            Summary = record.Summary,
            Description = record.Description,
            Location = record.Location,
            Uri = record.Uri,
            AllDay = record.AllDay,
            Approximate = record.Approximate,
            TimeZone = record.TimeZone,
            RecurrenceRule = record.RecurrenceRule,
            Confirmation = ToProtoConfirmation(record.Confirmation),
            Priority = record.Priority,
            ReadOnly = readOnly,
            CreateTime = Timestamp.FromDateTimeOffset(record.CreatedAt),
            UpdateTime = Timestamp.FromDateTimeOffset(record.UpdatedAt),
        };
        if (record.StartTime is { } startTime)
            proto.StartTime = Timestamp.FromDateTimeOffset(startTime);
        if (record.EndTime is { } endTime)
            proto.EndTime = Timestamp.FromDateTimeOffset(endTime);
        if (record.StartDate is { } startDate)
            proto.StartDate = ToProtoDate(startDate);
        if (record.EndDate is { } endDate)
            proto.EndDate = ToProtoDate(endDate);
        foreach (var ex in record.ExceptionTimes)
            proto.ExceptionTimes.Add(Timestamp.FromDateTimeOffset(ex));
        proto.Categories.AddRange(record.Categories);
        return proto;
    }

    public static CalendarOccurrence ToProto(ExpandedOccurrence occ, CalendarStore store)
    {
        var readOnly = !(store.CanManageCalendar(occ.Calendar.Id) && occ.Calendar.IsEditableByUser);
        var proto = new CalendarOccurrence
        {
            CalendarEvent = $"calendars/{occ.Calendar.Id}/events/{occ.Event.Id}",
            Calendar = $"calendars/{occ.Calendar.Id}",
            IcalUid = occ.Event.IcalUid,
            Summary = occ.Event.Summary,
            Description = occ.Event.Description,
            Location = occ.Event.Location,
            Uri = occ.Event.Uri,
            CalendarColor = occ.Calendar.Color,
            AllDay = occ.Event.AllDay,
            Approximate = occ.Event.Approximate,
            StartTime = Timestamp.FromDateTimeOffset(occ.StartTime),
            EndTime = Timestamp.FromDateTimeOffset(occ.EndTime),
            StartDate = ToProtoDate(occ.StartDate),
            EndDate = ToProtoDate(occ.EndDate),
            Confirmation = ToProtoConfirmation(occ.Event.Confirmation),
            Priority = occ.Event.Priority,
            ReadOnly = readOnly,
            Recurring = occ.Recurring,
        };
        proto.Categories.AddRange(occ.Event.Categories);
        return proto;
    }

    public static PluginCalendarEventDraft ToDraft(ProtoEvent ev, string fallbackTimeZone = "UTC") =>
        new(
            Uid: ev.IcalUid,
            Summary: ev.Summary,
            AllDay: ev.AllDay,
            Approximate: ev.Approximate,
            StartTime: ev.StartTime?.ToDateTimeOffset(),
            EndTime: ev.EndTime?.ToDateTimeOffset(),
            StartDate: FromProtoDate(ev.StartDate),
            EndDate: FromProtoDate(ev.EndDate),
            TimeZone: string.IsNullOrWhiteSpace(ev.TimeZone) ? fallbackTimeZone : ev.TimeZone,
            Description: ev.Description,
            Location: ev.Location,
            Uri: ev.Uri,
            RecurrenceRule: ev.RecurrenceRule,
            ExceptionTimes: ev.ExceptionTimes.Select(t => t.ToDateTimeOffset()).ToArray(),
            RecurrenceId: ev.RecurrenceId,
            Confirmation: FromProtoConfirmation(ev.Confirmation),
            Categories: ev.Categories.ToArray(),
            Priority: ev.Priority
        );

    public static PluginCalendarEventDraft ToDraft(CalendarEventRecord record) =>
        new(
            Uid: record.IcalUid,
            Summary: record.Summary,
            AllDay: record.AllDay,
            Approximate: record.Approximate,
            StartTime: record.StartTime,
            EndTime: record.EndTime,
            StartDate: record.StartDate,
            EndDate: record.EndDate,
            TimeZone: record.TimeZone,
            Description: record.Description,
            Location: record.Location,
            Uri: record.Uri,
            RecurrenceRule: record.RecurrenceRule,
            ExceptionTimes: record.ExceptionTimes,
            RecurrenceId: record.RecurrenceId,
            Confirmation: record.Confirmation,
            Categories: record.Categories,
            Priority: record.Priority
        );

    public static Date ToProtoDate(DateOnly value) =>
        new()
        {
            Year = value.Year,
            Month = value.Month,
            Day = value.Day,
        };

    public static DateOnly? FromProtoDate(Date? value)
    {
        if (value is null || (value.Year == 0 && value.Month == 0 && value.Day == 0))
            return null;
        try
        {
            return new DateOnly(value.Year, value.Month, value.Day);
        }
        catch (ArgumentOutOfRangeException error)
        {
            throw CalendarException.InvalidArgument(
                "INVALID_DATE",
                $"Invalid civil date {value.Year:D4}-{value.Month:D2}-{value.Day:D2}.",
                error
            );
        }
    }

    public static EventConfirmation ToProtoConfirmation(CalendarEventConfirmation value) =>
        value switch
        {
            CalendarEventConfirmation.Tentative => EventConfirmation.Tentative,
            CalendarEventConfirmation.Cancelled => EventConfirmation.Cancelled,
            _ => EventConfirmation.Confirmed,
        };

    public static CalendarEventConfirmation FromProtoConfirmation(EventConfirmation value) =>
        value switch
        {
            EventConfirmation.Tentative => CalendarEventConfirmation.Tentative,
            EventConfirmation.Cancelled => CalendarEventConfirmation.Cancelled,
            _ => CalendarEventConfirmation.Confirmed,
        };
}
