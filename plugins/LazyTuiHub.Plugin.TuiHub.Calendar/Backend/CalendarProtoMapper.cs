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
            TimeZone = record.TimeZone,
            RecurrenceRule = record.RecurrenceRule,
            Confirmation = ToProtoConfirmation(record.Confirmation),
            Priority = record.Priority,
            SemanticKind = ToProtoSemanticKind(record.SemanticKind),
            Importance = ToProtoImportance(record.Importance),
            Badge = record.Badge,
            OwnerPluginId = record.OwnerPluginId,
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
        if (record.Target is { } target)
        {
            proto.TargetReference = new EventTargetReference
            {
                DataType = target.DataType,
                Key = target.Key,
                RouteUri = target.RouteUri,
            };
        }
        foreach (var (key, value) in record.Attributes)
            proto.Attributes[key] = value;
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
            StartTime = Timestamp.FromDateTimeOffset(occ.StartTime),
            EndTime = Timestamp.FromDateTimeOffset(occ.EndTime),
            StartDate = ToProtoDate(occ.StartDate),
            EndDate = ToProtoDate(occ.EndDate),
            Confirmation = ToProtoConfirmation(occ.Event.Confirmation),
            Priority = occ.Event.Priority,
            SemanticKind = ToProtoSemanticKind(occ.Event.SemanticKind),
            Importance = ToProtoImportance(occ.Event.Importance),
            Badge = occ.Event.Badge,
            OwnerPluginId = occ.Event.OwnerPluginId,
            ReadOnly = readOnly,
            Recurring = occ.Recurring,
        };
        proto.Categories.AddRange(occ.Event.Categories);
        if (occ.Event.Target is { } target)
        {
            proto.TargetReference = new EventTargetReference
            {
                DataType = target.DataType,
                Key = target.Key,
                RouteUri = target.RouteUri,
            };
        }
        foreach (var (key, value) in occ.Event.Attributes)
            proto.Attributes[key] = value;
        return proto;
    }

    public static SummarizeChronicleResponse ToProto(ChronicleSummaryResult summary, CalendarStore store)
    {
        var response = new SummarizeChronicleResponse
        {
            Totals = new ChronicleTotals
            {
                TotalCount = summary.TotalCount,
                ScheduleCount = summary.ScheduleCount,
                RecordCount = summary.RecordCount,
                MilestoneCount = summary.MilestoneCount,
                LowImportanceCount = summary.LowCount,
                NormalImportanceCount = summary.NormalCount,
                HighImportanceCount = summary.HighCount,
                LandmarkImportanceCount = summary.LandmarkCount,
            },
            Truncated = summary.Truncated,
        };
        foreach (var bucket in summary.DayBuckets)
        {
            response.DayBuckets.Add(
                new ChronicleDayBucket
                {
                    Date = ToProtoDate(bucket.Date),
                    ScheduleCount = bucket.ScheduleCount,
                    RecordCount = bucket.RecordCount,
                    MilestoneCount = bucket.MilestoneCount,
                    HighestImportance = ToProtoImportance(bucket.HighestImportance),
                }
            );
        }
        foreach (var highlight in summary.Highlights)
            response.Highlights.Add(ToProto(highlight, store));
        return response;
    }

    public static PluginCalendarEventDraft ToDraft(ProtoEvent ev, string fallbackTimeZone = "UTC")
    {
        PluginEventTarget? target = ev.TargetReference is not null
            ? new(ev.TargetReference.DataType, ev.TargetReference.Key, ev.TargetReference.RouteUri)
            : null;
        return new(
            Uid: ev.IcalUid,
            Summary: ev.Summary,
            AllDay: ev.AllDay,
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
            Priority: ev.Priority,
            SemanticKind: FromProtoSemanticKind(ev.SemanticKind),
            Importance: FromProtoImportance(ev.Importance),
            Badge: ev.Badge,
            Target: target,
            Attributes: ev.Attributes.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            OwnerPluginId: ev.OwnerPluginId
        );
    }

    public static PluginCalendarEventDraft ToDraft(CalendarEventRecord record) =>
        new(
            Uid: record.IcalUid,
            Summary: record.Summary,
            AllDay: record.AllDay,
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
            Priority: record.Priority,
            SemanticKind: record.SemanticKind,
            Importance: record.Importance,
            Badge: record.Badge,
            Target: record.Target,
            Attributes: record.Attributes,
            OwnerPluginId: record.OwnerPluginId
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

    public static EventSemanticKind ToProtoSemanticKind(CalendarEventKind value) =>
        value switch
        {
            CalendarEventKind.Record => EventSemanticKind.Record,
            CalendarEventKind.Milestone => EventSemanticKind.Milestone,
            _ => EventSemanticKind.Schedule,
        };

    public static CalendarEventKind FromProtoSemanticKind(EventSemanticKind value) =>
        value switch
        {
            EventSemanticKind.Record => CalendarEventKind.Record,
            EventSemanticKind.Milestone => CalendarEventKind.Milestone,
            _ => CalendarEventKind.Schedule,
        };

    public static EventImportance ToProtoImportance(CalendarEventImportance value) =>
        value switch
        {
            CalendarEventImportance.Low => EventImportance.Low,
            CalendarEventImportance.Normal => EventImportance.Normal,
            CalendarEventImportance.High => EventImportance.High,
            CalendarEventImportance.Landmark => EventImportance.Landmark,
            _ => EventImportance.Unspecified,
        };

    public static CalendarEventImportance FromProtoImportance(EventImportance value) =>
        value switch
        {
            EventImportance.Low => CalendarEventImportance.Low,
            EventImportance.Normal => CalendarEventImportance.Normal,
            EventImportance.High => CalendarEventImportance.High,
            EventImportance.Landmark => CalendarEventImportance.Landmark,
            _ => CalendarEventImportance.Unspecified,
        };
}
