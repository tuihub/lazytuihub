using Google.Protobuf.Collections;
using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Plugin.TuiHub.Calendar.Api;
using ProtoEvent = LazyTuiHub.Api.Calendar.V1.CalendarEvent;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed partial class CalendarApplication
{
    private static readonly HashSet<string> MutableEventFields = new(StringComparer.Ordinal)
    {
        "summary",
        "description",
        "location",
        "uri",
        "all_day",
        "start_time",
        "end_time",
        "start_date",
        "end_date",
        "time_zone",
        "recurrence_rule",
        "exception_times",
        "confirmation",
        "categories",
        "priority",
        "semantic_kind",
        "importance",
        "badge",
        "target_reference",
        "attributes",
    };

    public Task<ProtoEvent> CreateCalendarEventAsync(
        CreateCalendarEventRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(async () =>
        {
            var calendarId = CalendarServicePaths.CreateCalendarEventParentCalendarId(request.Parent);
            var input = request.CalendarEvent
                ?? throw CalendarException.InvalidArgument("MISSING_EVENT", "Provide a calendar event.");
            var calendar = RequireEditableCalendar(calendarId, "created");

            var draft = CalendarProtoMapper.ToDraft(input, calendar.TimeZone);
            if (string.IsNullOrWhiteSpace(draft.Uid))
                draft = draft with { Uid = Guid.NewGuid().ToString("D") };

            var remoteHref = string.Empty;
            var remoteEtag = string.Empty;
            if (calendar.SourceKind == CalendarSourceKind.Caldav)
            {
                var candidate = BuildCandidateRecord(calendar, draft, existing: null);
                var put = await calDavSync.PushCreateEventAsync(calendar, candidate, cancellationToken);
                remoteHref = put.RemoteHref;
                remoteEtag = put.Etag;
            }

            var created = store.CreateEvent(
                calendarId,
                draft,
                request.CalendarEventId,
                request.RequestId,
                remoteHref,
                remoteEtag
            );
            NotifyChanged("event");
            return CalendarProtoMapper.ToProto(created, readOnly: false);
        });

    public Task<ListCalendarEventsResponse> ListCalendarEventsAsync(
        ListCalendarEventsRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var calendarId = CalendarServicePaths.CreateCalendarEventParentCalendarId(request.Parent);
            var calendar = store.GetCalendar(calendarId);
            var size = PageTokens.PageSize(request.PageSize);
            var scope = CalendarStore.CalendarUri(store.CurrentAccount, calendarId) + "/events";
            var after = tokens.Decode(scope, request.PageToken, string.Empty);
            var rows = store.ListEvents(calendarId, after, (long)size + 1);
            var readOnly = !(store.CanManageCalendar(calendarId) && calendar.IsEditableByUser);
            var response = new ListCalendarEventsResponse();
            response.CalendarEvents.AddRange(rows.Take(size).Select(ev => CalendarProtoMapper.ToProto(ev, readOnly)));
            if (rows.Count > size)
                response.NextPageToken = tokens.Encode(scope, rows[size - 1].Id);
            return Task.FromResult(response);
        });

    public Task<ProtoEvent> GetCalendarEventAsync(
        GetCalendarEventRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var calendarId = CalendarServicePaths.GetCalendarEventNameCalendarId(request.Name);
            var eventId = CalendarServicePaths.EventId(request.Name);
            var calendar = store.GetCalendar(calendarId);
            var ev = store.GetEvent(calendarId, eventId);
            var readOnly = !(store.CanManageCalendar(calendarId) && calendar.IsEditableByUser);
            return Task.FromResult(CalendarProtoMapper.ToProto(ev, readOnly));
        });

    public Task<ProtoEvent> UpdateCalendarEventAsync(
        UpdateCalendarEventRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(async () =>
        {
            var input = request.CalendarEvent
                ?? throw CalendarException.InvalidArgument("MISSING_EVENT", "Provide a calendar event.");
            var calendarId = CalendarServicePaths.GetCalendarEventNameCalendarId(input.Name);
            var eventId = CalendarServicePaths.EventId(input.Name);
            var calendar = RequireEditableCalendar(calendarId, "modified");

            var current = store.GetEvent(calendarId, eventId);
            var mergedDraft = MergeEventUpdate(current, input, request.UpdateMask);

            string? nextHref = null;
            string? nextEtag = null;
            if (calendar.SourceKind == CalendarSourceKind.Caldav)
            {
                var candidate = BuildCandidateRecord(calendar, mergedDraft, current);
                var put = await calDavSync.PushUpdateEventAsync(calendar, current, candidate, cancellationToken);
                nextHref = put.RemoteHref;
                nextEtag = put.Etag;
            }

            var updated = store.UpdateEvent(calendarId, eventId, mergedDraft, nextHref, nextEtag);
            NotifyChanged("event");
            return CalendarProtoMapper.ToProto(updated, readOnly: false);
        });

    public Task<Empty> DeleteCalendarEventAsync(
        DeleteCalendarEventRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(async () =>
        {
            var calendarId = CalendarServicePaths.GetCalendarEventNameCalendarId(request.Name);
            var eventId = CalendarServicePaths.EventId(request.Name);
            var calendar = RequireEditableCalendar(calendarId, "deleted");

            var current = store.GetEvent(calendarId, eventId);
            if (calendar.SourceKind == CalendarSourceKind.Caldav)
                await calDavSync.PushDeleteEventAsync(calendar, current, cancellationToken);

            store.DeleteEvent(calendarId, eventId);
            NotifyChanged("event");
            return new Empty();
        });

    public Task<QueryOccurrencesResponse> QueryOccurrencesAsync(
        QueryOccurrencesRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (calendarsById, events, options) = LoadQueryInputs(
                request.RangeStartTime,
                request.RangeEndTime,
                request.ViewerTimeZone,
                request.Calendars,
                request.SemanticKinds,
                request.MinImportance,
                request.Query,
                request.IncludeHiddenCalendars
            );
            var expanded = OccurrenceExpander.Expand(calendarsById, events, options);
            var response = new QueryOccurrencesResponse { Truncated = expanded.Truncated };
            response.Occurrences.AddRange(expanded.Occurrences.Select(occ => CalendarProtoMapper.ToProto(occ, store)));
            return Task.FromResult(response);
        });

    public Task<SummarizeChronicleResponse> SummarizeChronicleAsync(
        SummarizeChronicleRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (calendarsById, events, options) = LoadQueryInputs(
                request.RangeStartTime,
                request.RangeEndTime,
                request.ViewerTimeZone,
                request.Calendars,
                request.SemanticKinds,
                request.MinImportance,
                request.Query,
                request.IncludeHiddenCalendars
            );
            var summary = ChronicleAggregator.Summarize(calendarsById, events, options, request.HighlightLimit);
            return Task.FromResult(CalendarProtoMapper.ToProto(summary, store));
        });

    public Task<SyncPluginCalendarResponse> SyncPluginCalendarAsync(
        SyncPluginCalendarRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var spec = new PluginCalendarSpec(
                OwnerPluginId: request.OwnerPluginId,
                ExternalCalendarKey: request.ExternalCalendarKey,
                DisplayName: request.DisplayName,
                LocalizedTitles: request.LocalizedTitles.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value,
                    StringComparer.Ordinal
                ),
                Description: request.Description,
                Color: request.Color,
                TimeZone: string.IsNullOrWhiteSpace(request.TimeZone) ? "UTC" : request.TimeZone
            );
            var drafts = request.Events.Select(ev => CalendarProtoMapper.ToDraft(ev, spec.TimeZone)).ToArray();
            var result = store.UpsertPluginEvents(new(spec, drafts, request.PruneMissingEvents));
            NotifyChanged("plugin");
            var calendar = store.GetCalendar(result.CalendarId);
            return Task.FromResult(
                new SyncPluginCalendarResponse
                {
                    Calendar = CalendarProtoMapper.ToProto(calendar, store),
                    UpsertedEventCount = result.UpsertedCount,
                    RemovedEventCount = result.RemovedCount,
                }
            );
        });

    public Task<RemovePluginEventsResponse> RemovePluginEventsAsync(
        RemovePluginEventsRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var removed = store.DeletePluginEvents(
                new(request.OwnerPluginId, request.ExternalCalendarKey, request.IcalUids.ToArray())
            );
            if (removed > 0)
                NotifyChanged("plugin");
            return Task.FromResult(new RemovePluginEventsResponse { RemovedEventCount = removed });
        });

    private CalendarRecord RequireEditableCalendar(string calendarId, string verb)
    {
        var calendar = store.GetCalendar(calendarId);
        if (!store.CanManageCalendar(calendarId))
            throw new LazyTuiHub.Framework.AccessDeniedException();
        if (!calendar.IsEditableByUser)
            throw CalendarException.FailedPrecondition(
                "CALENDAR_READ_ONLY",
                $"Events in read-only calendars cannot be {verb} directly."
            );
        return calendar;
    }

    private (
        Dictionary<string, CalendarRecord> Calendars,
        IReadOnlyList<CalendarEventRecord> Events,
        OccurrenceQueryOptions Options
    ) LoadQueryInputs(
        Timestamp? rangeStart,
        Timestamp? rangeEnd,
        string viewerTimeZone,
        RepeatedField<string> requestedCalendars,
        RepeatedField<EventSemanticKind> semanticKinds,
        EventImportance minImportance,
        string query,
        bool includeHidden
    )
    {
        if (rangeStart is null || rangeEnd is null)
            throw CalendarException.InvalidArgument(
                "INVALID_TIME_RANGE",
                "Both range_start_time and range_end_time are required."
            );
        var start = rangeStart.ToDateTimeOffset().ToUniversalTime();
        var end = rangeEnd.ToDateTimeOffset().ToUniversalTime();
        if (end <= start)
            throw CalendarException.InvalidArgument(
                "INVALID_TIME_RANGE",
                "range_end_time must be strictly after range_start_time."
            );

        var readable = store.ListCalendars(new());
        Dictionary<string, CalendarRecord> selected;
        if (requestedCalendars.Count > 0)
        {
            var requestedIds = requestedCalendars
                .Select(CalendarServicePaths.CalendarId)
                .ToHashSet(StringComparer.Ordinal);
            selected = readable.Where(c => requestedIds.Contains(c.Id)).ToDictionary(c => c.Id, StringComparer.Ordinal);
        }
        else
        {
            selected = readable.Where(c => includeHidden || c.Visible).ToDictionary(c => c.Id, StringComparer.Ordinal);
        }

        var kinds = semanticKinds
            .Where(k => k != EventSemanticKind.Unspecified)
            .Select(CalendarProtoMapper.FromProtoSemanticKind)
            .ToHashSet();

        var events = store.ListEventsForCalendars(selected.Keys);
        var options = new OccurrenceQueryOptions(
            start,
            end,
            string.IsNullOrWhiteSpace(viewerTimeZone) ? "UTC" : viewerTimeZone,
            kinds,
            CalendarProtoMapper.FromProtoImportance(minImportance),
            query ?? string.Empty
        );
        return (selected, events, options);
    }

    private static PluginCalendarEventDraft MergeEventUpdate(
        CalendarEventRecord current,
        ProtoEvent input,
        FieldMask? updateMask
    )
    {
        var paths = NormalizeMask(updateMask);
        var all = paths.Count == 0 || paths.Contains("*");
        if (!all)
            ValidateEventUpdateMask(paths);

        var draft = CalendarProtoMapper.ToDraft(current);
        var incoming = CalendarProtoMapper.ToDraft(input, current.TimeZone);
        if (all)
            return incoming with
            {
                Uid = draft.Uid,
                RecurrenceId = draft.RecurrenceId,
                OwnerPluginId = draft.OwnerPluginId,
            };

        var (nextImportance, nextPriority) = MergeImportanceAndPriority(draft, incoming, paths);
        var merged = draft with { Importance = nextImportance, Priority = nextPriority };
        foreach (var path in paths)
            merged = ApplySingleEventField(merged, incoming, path);
        return merged;
    }

    private static PluginCalendarEventDraft ApplySingleEventField(
        PluginCalendarEventDraft current,
        PluginCalendarEventDraft incoming,
        string path
    ) => ApplyScheduleField(current, incoming, path) ?? ApplyDetailField(current, incoming, path) ?? current;

    private static PluginCalendarEventDraft? ApplyScheduleField(
        PluginCalendarEventDraft current,
        PluginCalendarEventDraft incoming,
        string path
    ) =>
        path switch
        {
            "all_day" => current with { AllDay = incoming.AllDay },
            "start_time" => current with { StartTime = incoming.StartTime },
            "end_time" => current with { EndTime = incoming.EndTime },
            "start_date" => current with { StartDate = incoming.StartDate },
            "end_date" => current with { EndDate = incoming.EndDate },
            "time_zone" => current with { TimeZone = incoming.TimeZone },
            "recurrence_rule" => current with { RecurrenceRule = incoming.RecurrenceRule },
            "exception_times" => current with { ExceptionTimes = incoming.ExceptionTimes },
            _ => null,
        };

    private static PluginCalendarEventDraft? ApplyDetailField(
        PluginCalendarEventDraft current,
        PluginCalendarEventDraft incoming,
        string path
    ) =>
        path switch
        {
            "summary" => current with { Summary = incoming.Summary },
            "description" => current with { Description = incoming.Description },
            "location" => current with { Location = incoming.Location },
            "uri" => current with { Uri = incoming.Uri },
            "confirmation" => current with { Confirmation = incoming.Confirmation },
            "categories" => current with { Categories = incoming.Categories },
            "semantic_kind" => current with { SemanticKind = incoming.SemanticKind },
            "badge" => current with { Badge = incoming.Badge },
            "target_reference" => current with { Target = incoming.Target },
            "attributes" => current with { Attributes = incoming.Attributes },
            _ => null,
        };

    private static (CalendarEventImportance Importance, int Priority) MergeImportanceAndPriority(
        PluginCalendarEventDraft draft,
        PluginCalendarEventDraft incoming,
        HashSet<string> paths
    )
    {
        var hasImportance = paths.Contains("importance");
        var hasPriority = paths.Contains("priority");
        var nextImportance = hasImportance ? incoming.Importance : draft.Importance;
        var nextPriority = hasPriority ? incoming.Priority : draft.Priority;
        if (hasImportance && !hasPriority)
            nextPriority = 0;
        else if (hasPriority && !hasImportance)
            nextImportance = CalendarEventImportance.Unspecified;
        return (nextImportance, nextPriority);
    }

    private static void ValidateEventUpdateMask(HashSet<string> paths)
    {
        var invalid = paths.FirstOrDefault(path => !MutableEventFields.Contains(path));
        if (invalid is not null)
            throw CalendarException.InvalidArgument(
                "INVALID_UPDATE_MASK",
                $"Field '{invalid}' is not mutable on CalendarEvent."
            );
    }

    private static CalendarEventRecord BuildCandidateRecord(
        CalendarRecord calendar,
        PluginCalendarEventDraft draft,
        CalendarEventRecord? existing
    )
    {
        var summary = draft.Summary?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(summary))
            throw CalendarException.InvalidArgument("MISSING_SUMMARY", "Event summary is required.");
        var (allDay, startTime, endTime, startDate, endDate) = CalendarSemantics.NormalizeEventBounds(
            draft.AllDay,
            draft.StartTime,
            draft.EndTime,
            draft.StartDate,
            draft.EndDate
        );
        var timeZone = CalendarSemantics.NormalizeTimeZoneId(draft.TimeZone);
        var rrule = CalendarSemantics.ValidateRecurrenceRule(draft.RecurrenceRule);
        var (importance, priority) = CalendarSemantics.NormalizeImportanceAndPriority(draft.Importance, draft.Priority);
        var now = DateTimeOffset.UtcNow;

        return new(
            Id: existing?.Id ?? Guid.NewGuid().ToString("D"),
            AccountId: calendar.AccountId,
            CalendarId: calendar.Id,
            IcalUid: string.IsNullOrWhiteSpace(draft.Uid) ? Guid.NewGuid().ToString("D") : draft.Uid.Trim(),
            RecurrenceId: draft.RecurrenceId?.Trim() ?? string.Empty,
            Summary: summary,
            Description: draft.Description ?? string.Empty,
            Location: draft.Location ?? string.Empty,
            Uri: draft.Uri?.Trim() ?? string.Empty,
            AllDay: allDay,
            StartTime: startTime,
            EndTime: endTime,
            StartDate: startDate,
            EndDate: endDate,
            TimeZone: timeZone,
            RecurrenceRule: rrule,
            ExceptionTimes: draft.ExceptionTimes ?? [],
            Confirmation: draft.Confirmation,
            Categories: draft.Categories ?? [],
            Priority: priority,
            SemanticKind: draft.SemanticKind,
            Importance: importance,
            Badge: draft.Badge?.Trim() ?? string.Empty,
            OwnerPluginId: draft.OwnerPluginId?.Trim() ?? string.Empty,
            Target: draft.Target,
            Attributes: draft.Attributes ?? new Dictionary<string, string>(StringComparer.Ordinal),
            RemoteHref: existing?.RemoteHref ?? string.Empty,
            RemoteEtag: existing?.RemoteEtag ?? string.Empty,
            CreatedAt: existing?.CreatedAt ?? now,
            UpdatedAt: now
        );
    }
}
