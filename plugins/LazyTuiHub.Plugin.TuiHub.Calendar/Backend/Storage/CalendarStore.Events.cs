using System.Data.Common;
using System.Text.Json;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed partial class CalendarStore
{
    private const string EventSelectColumns = """
        id, account_id, calendar_id, ical_uid, recurrence_id, summary, description,
        location, uri, all_day, approximate, start_utc, end_utc, start_date, end_date, time_zone,
        recurrence_rule, exception_times_json, confirmation, categories_json, priority,
        remote_href, remote_etag, created_utc, updated_utc
        """;

    public CalendarEventRecord CreateEvent(
        string calendarId,
        PluginCalendarEventDraft draft,
        string? eventId = null,
        string requestId = "",
        string remoteHref = "",
        string remoteEtag = "",
        bool allowReadOnlyCalendar = false
    )
    {
        var normalizedEventId = CalendarSemantics.NormalizeOptionalUuid(eventId, "INVALID_EVENT_ID", "event ID");
        var normalizedRequestId = CalendarSemantics.NormalizeRequestId(requestId);
        var prepared = PrepareDraft(draft);

        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var account = access.CurrentSpace;
                var calendar = ReadCalendarByIdCore(connection, transaction, account, calendarId)
                    ?? throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);
                if (!allowReadOnlyCalendar && !calendar.IsEditableByUser)
                    throw CalendarException.FailedPrecondition(
                        CalendarReadOnlyReason,
                        "Events in read-only calendars cannot be created directly."
                    );

                if (
                    FindEventByRequestId(connection, transaction, account, calendarId, normalizedRequestId) is
                    { } existing
                )
                {
                    if (!string.Equals(existing.Summary, prepared.Summary, StringComparison.Ordinal))
                        throw CalendarException.InvalidArgument(
                            "REQUEST_ID_REUSED",
                            "The request ID was already used for a different event."
                        );
                    return existing;
                }

                var id = string.IsNullOrEmpty(normalizedEventId) ? Guid.NewGuid().ToString("D") : normalizedEventId;
                var now = DateTimeOffset.UtcNow;
                return InsertEventCore(
                    connection,
                    transaction,
                    account,
                    calendarId,
                    id,
                    prepared,
                    remoteHref,
                    remoteEtag,
                    normalizedRequestId,
                    now
                );
            },
            calendarId
        );
    }

    public IReadOnlyList<CalendarEventRecord> ListEvents(
        string calendarId,
        string afterId = "",
        long count = long.MaxValue
    )
    {
        var account = access.CurrentSpace;
        using var connection = db.Open(access, CalendarsResource, AccessMode.Read, calendarId);
        if (ReadCalendarByIdCore(connection, null, account, calendarId) is null)
            throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);

        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT {EventSelectColumns}
            FROM events
            WHERE account_id = $account AND calendar_id = $calendarId AND id > $after
            ORDER BY id
            LIMIT $count
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        cmd.AddValue("$after", afterId);
        cmd.AddValue("$count", count);
        return ReadEventList(cmd);
    }

    public IReadOnlyList<CalendarEventRecord> ListEventsForCalendars(IReadOnlyCollection<string> calendarIds)
    {
        if (calendarIds.Count == 0)
            return [];
        var account = access.CurrentSpace;
        using var connection = db.OpenScoped(access);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT {EventSelectColumns}
            FROM events
            WHERE account_id = $account
              AND calendar_id IN (SELECT value FROM json_each($calendarIds))
            ORDER BY calendar_id, id
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue("$calendarIds", JsonSerializer.Serialize(calendarIds));
        return ReadEventList(cmd);
    }

    public CalendarEventRecord GetEvent(string calendarId, string eventId)
    {
        var account = access.CurrentSpace;
        using var connection = db.Open(access, CalendarsResource, AccessMode.Read, calendarId);
        return ReadEventByIdCore(connection, null, account, calendarId, eventId)
            ?? throw CalendarException.NotFound("EVENT_NOT_FOUND", "The calendar event does not exist.");
    }

    public CalendarEventRecord UpdateEvent(
        string calendarId,
        string eventId,
        PluginCalendarEventDraft updatedDraft,
        string? remoteHref = null,
        string? remoteEtag = null,
        bool allowReadOnlyCalendar = false
    )
    {
        var prepared = PrepareDraft(updatedDraft);
        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var account = access.CurrentSpace;
                var calendar = ReadCalendarByIdCore(connection, transaction, account, calendarId)
                    ?? throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);
                if (!allowReadOnlyCalendar && !calendar.IsEditableByUser)
                    throw CalendarException.FailedPrecondition(
                        CalendarReadOnlyReason,
                        "Events in read-only calendars cannot be modified directly."
                    );

                var current = ReadEventByIdCore(connection, transaction, account, calendarId, eventId)
                    ?? throw CalendarException.NotFound("EVENT_NOT_FOUND", "The calendar event does not exist.");

                var nextHref = remoteHref ?? current.RemoteHref;
                var nextEtag = remoteEtag ?? current.RemoteEtag;
                var now = DateTimeOffset.UtcNow;
                UpdateEventRow(
                    connection,
                    transaction,
                    account,
                    calendarId,
                    eventId,
                    prepared,
                    nextHref,
                    nextEtag,
                    now
                );

                return ReadEventByIdCore(connection, transaction, account, calendarId, eventId)!;
            },
            calendarId
        );
    }

    public void DeleteEvent(string calendarId, string eventId, bool allowReadOnlyCalendar = false)
    {
        var account = access.CurrentSpace;
        db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var calendar = ReadCalendarByIdCore(connection, transaction, account, calendarId)
                    ?? throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);
                if (!allowReadOnlyCalendar && !calendar.IsEditableByUser)
                    throw CalendarException.FailedPrecondition(
                        CalendarReadOnlyReason,
                        "Events in read-only calendars cannot be deleted directly."
                    );

                using var cmd = connection.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText =
                    "DELETE FROM events WHERE account_id = $account AND calendar_id = $calendarId AND id = $id";
                cmd.AddValue(AccountParam, account);
                cmd.AddValue(CalendarIdParam, calendarId);
                cmd.AddValue(IdParam, eventId);
                if (cmd.ExecuteNonQuery() == 0)
                    throw CalendarException.NotFound("EVENT_NOT_FOUND", "The calendar event does not exist.");
            },
            calendarId
        );
    }

    public (CalendarRecord Calendar, int Imported, int Updated, int Removed) ImportIcsIntoLocalCalendar(
        string calendarId,
        ParsedIcsCalendar parsed,
        bool replaceExisting
    )
    {
        var preparedEvents = parsed.Events.Select(PrepareIcsDraft).ToArray();
        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var account = access.CurrentSpace;
                var calendar = ReadCalendarByIdCore(connection, transaction, account, calendarId)
                    ?? throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);
                if (calendar.SourceKind != CalendarSourceKind.Local)
                    throw CalendarException.FailedPrecondition(
                        CalendarReadOnlyReason,
                        "Only local calendars accept direct .ics imports."
                    );

                var (imported, updated, removed) = ReconcileEventsByUidCore(
                    connection,
                    transaction,
                    account,
                    calendarId,
                    preparedEvents,
                    pruneMissing: replaceExisting
                );
                var refreshed = ReadCalendarByIdCore(connection, transaction, account, calendarId)!;
                return (refreshed, imported, updated, removed);
            },
            calendarId
        );
    }

    public SubscriptionApplyResult ApplySubscriptionSnapshot(string calendarId, ParsedIcsCalendar parsed)
    {
        var preparedEvents = parsed.Events.Select(PrepareIcsDraft).ToArray();
        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var account = access.CurrentSpace;
                var calendar = ReadCalendarByIdCore(connection, transaction, account, calendarId)
                    ?? throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);
                if (calendar.SourceKind != CalendarSourceKind.Subscription)
                    throw CalendarException.FailedPrecondition(
                        "INVALID_CALENDAR_SOURCE",
                        "Only subscription calendars accept subscription snapshots."
                    );

                var now = DateTimeOffset.UtcNow;
                var nextUpstreamTitle = !string.IsNullOrWhiteSpace(parsed.UpstreamTitle)
                    ? parsed.UpstreamTitle.Trim()
                    : calendar.UpstreamTitle;
                var nextDesc =
                    !string.IsNullOrWhiteSpace(parsed.Description) && string.IsNullOrWhiteSpace(calendar.Description)
                        ? parsed.Description.Trim()
                        : calendar.Description;

                using (var updateCal = connection.CreateCommand())
                {
                    updateCal.Transaction = transaction;
                    updateCal.CommandText = """
                        UPDATE calendars
                        SET upstream_title = $upstreamTitle,
                            description = $desc,
                            last_sync_utc = $now,
                            last_sync_error = '',
                            updated_utc = $now
                        WHERE account_id = $account AND id = $id
                        """;
                    updateCal.AddValue(UpstreamTitleParam, nextUpstreamTitle);
                    updateCal.AddValue(DescParam, nextDesc);
                    updateCal.AddValue(NowParam, FormatUtc(now));
                    updateCal.AddValue(AccountParam, account);
                    updateCal.AddValue(IdParam, calendarId);
                    updateCal.ExecuteNonQuery();
                }

                var (imported, updated, removed) = ReconcileEventsByUidCore(
                    connection,
                    transaction,
                    account,
                    calendarId,
                    preparedEvents,
                    pruneMissing: true
                );
                return new SubscriptionApplyResult(calendarId, imported + updated, removed);
            },
            calendarId
        );
    }

    public CalendarRecord EnsurePluginCalendar(PluginCalendarSpec spec)
    {
        ValidatePluginSpec(spec);
        var normalizedTz = CalendarSemantics.NormalizeTimeZoneId(spec.TimeZone);
        var normalizedColor = CalendarSemantics.NormalizeColor(spec.Color);
        var localizedJson = JsonSerializer.Serialize(
            spec.LocalizedTitles ?? new Dictionary<string, string>(StringComparer.Ordinal),
            JsonOptions
        );

        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
                EnsurePluginCalendarCore(
                    connection,
                    transaction,
                    access.CurrentSpace,
                    spec,
                    normalizedTz,
                    normalizedColor,
                    localizedJson
                )
        );
    }

    public CalendarSyncResult UpsertPluginEvents(PluginCalendarUpsertBatch batch)
    {
        ValidatePluginSpec(batch.Calendar);
        var normalizedTz = CalendarSemantics.NormalizeTimeZoneId(batch.Calendar.TimeZone);
        var normalizedColor = CalendarSemantics.NormalizeColor(batch.Calendar.Color);
        var localizedJson = JsonSerializer.Serialize(
            batch.Calendar.LocalizedTitles ?? new Dictionary<string, string>(StringComparer.Ordinal),
            JsonOptions
        );
        var preparedEvents = batch.Events.Select(PrepareDraft).ToArray();

        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var account = access.CurrentSpace;
                var calendar = EnsurePluginCalendarCore(
                    connection,
                    transaction,
                    account,
                    batch.Calendar,
                    normalizedTz,
                    normalizedColor,
                    localizedJson
                );
                var (imported, updated, removed) = ReconcileEventsByUidCore(
                    connection,
                    transaction,
                    account,
                    calendar.Id,
                    preparedEvents,
                    pruneMissing: batch.PruneMissingEvents
                );
                var now = DateTimeOffset.UtcNow;
                using (var touch = connection.CreateCommand())
                {
                    touch.Transaction = transaction;
                    touch.CommandText = """
                        UPDATE calendars
                        SET last_sync_utc = $now, last_sync_error = '', updated_utc = $now
                        WHERE account_id = $account AND id = $id
                        """;
                    touch.AddValue(NowParam, FormatUtc(now));
                    touch.AddValue(AccountParam, account);
                    touch.AddValue(IdParam, calendar.Id);
                    touch.ExecuteNonQuery();
                }

                return new CalendarSyncResult(calendar.Id, imported + updated, removed);
            }
        );
    }

    public int DeletePluginEvents(PluginCalendarDeleteBatch batch)
    {
        var pluginId = batch.OwnerPluginId?.Trim() ?? string.Empty;
        var calendarKey = batch.ExternalCalendarKey?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(pluginId))
            throw CalendarException.InvalidArgument("MISSING_PLUGIN_ID", "owner_plugin_id is required.");
        if (string.IsNullOrEmpty(calendarKey))
            throw CalendarException.InvalidArgument("MISSING_CALENDAR_KEY", "external_calendar_key is required.");
        var uids = batch
            .Uids.Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => u.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (uids.Length == 0)
            return 0;

        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var account = access.CurrentSpace;
                var calendar = FindPluginCalendar(connection, transaction, account, pluginId, calendarKey);
                if (calendar is null)
                    return 0;

                access.Require(CalendarsResource, AccessMode.Read | AccessMode.Write, calendar.Id);
                using var cmd = connection.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText = """
                    DELETE FROM events
                    WHERE account_id = $account
                      AND calendar_id = $calendarId
                      AND ical_uid IN (SELECT value FROM json_each($uids))
                    """;
                cmd.AddValue(AccountParam, account);
                cmd.AddValue(CalendarIdParam, calendar.Id);
                cmd.AddValue("$uids", JsonSerializer.Serialize(uids));
                return cmd.ExecuteNonQuery();
            }
        );
    }

    private CalendarRecord EnsurePluginCalendarCore(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        PluginCalendarSpec spec,
        string normalizedTz,
        string normalizedColor,
        string localizedJson
    )
    {
        var pluginId = spec.OwnerPluginId.Trim();
        var calendarKey = spec.ExternalCalendarKey.Trim();
        var upstreamTitle = spec.DisplayName.Trim();
        var now = DateTimeOffset.UtcNow;

        if (FindPluginCalendar(connection, transaction, account, pluginId, calendarKey) is { } existing)
        {
            access.Require(CalendarsResource, AccessMode.Read | AccessMode.Write, existing.Id);
            using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE calendars
                SET upstream_title = $upstreamTitle,
                    localized_titles_json = $localized,
                    description = CASE WHEN description = '' THEN $desc ELSE description END,
                    color = CASE WHEN color = '' THEN $color ELSE color END,
                    updated_utc = $now
                WHERE account_id = $account AND id = $id
                """;
            update.AddValue(UpstreamTitleParam, upstreamTitle);
            update.AddValue("$localized", localizedJson);
            update.AddValue(DescParam, spec.Description);
            update.AddValue(ColorParam, normalizedColor);
            update.AddValue(NowParam, FormatUtc(now));
            update.AddValue(AccountParam, account);
            update.AddValue(IdParam, existing.Id);
            update.ExecuteNonQuery();
            return ReadCalendarByIdCore(connection, transaction, account, existing.Id)!;
        }

        var id = Guid.NewGuid().ToString("D");
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO calendars (
                id, account_id, source_kind, upstream_title, user_title_override,
                localized_titles_json, description, color, time_zone, visible,
                owner_plugin_id, external_calendar_key, created_utc, updated_utc
            ) VALUES (
                $id, $account, $kind, $upstreamTitle, '',
                $localized, $desc, $color, $tz, 1,
                $pluginId, $calendarKey, $now, $now
            )
            """;
        insert.AddValue(IdParam, id);
        insert.AddValue(AccountParam, account);
        insert.AddValue("$kind", (int)CalendarSourceKind.Plugin);
        insert.AddValue(UpstreamTitleParam, upstreamTitle);
        insert.AddValue("$localized", localizedJson);
        insert.AddValue(DescParam, spec.Description);
        insert.AddValue(ColorParam, normalizedColor);
        insert.AddValue("$tz", normalizedTz);
        insert.AddValue("$pluginId", pluginId);
        insert.AddValue("$calendarKey", calendarKey);
        insert.AddValue(NowParam, FormatUtc(now));
        insert.ExecuteNonQuery();
        return ReadCalendarByIdCore(connection, transaction, account, id)!;
    }

    private static CalendarRecord? FindPluginCalendar(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string pluginId,
        string calendarKey
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"""
            SELECT {CalendarSelectColumns}
            FROM calendars c
            WHERE c.account_id = $account AND c.owner_plugin_id = $pluginId AND c.external_calendar_key = $calendarKey
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue("$pluginId", pluginId);
        cmd.AddValue("$calendarKey", calendarKey);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadCalendarRow(reader) : null;
    }

    private static (int Imported, int Updated, int Removed) ReconcileEventsByUidCore(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string calendarId,
        PreparedEventDraft[] drafts,
        bool pruneMissing
    )
    {
        var existingByKey = LoadEventKeysByUid(connection, transaction, account, calendarId);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var now = DateTimeOffset.UtcNow;
        var imported = 0;
        var updated = 0;

        foreach (var draft in drafts)
        {
            var key = (draft.IcalUid, draft.RecurrenceId);
            if (existingByKey.TryGetValue(key, out var existingId))
            {
                UpdateEventRow(connection, transaction, account, calendarId, existingId, draft, null, null, now);
                seenIds.Add(existingId);
                updated++;
            }
            else
            {
                var id = Guid.NewGuid().ToString("D");
                _ = InsertEventCore(connection, transaction, account, calendarId, id, draft, "", "", "", now);
                existingByKey[key] = id;
                seenIds.Add(id);
                imported++;
            }
        }

        var removed = 0;
        if (pruneMissing)
        {
            var toDelete = existingByKey.Values.Where(id => !seenIds.Contains(id)).ToArray();
            if (toDelete.Length > 0)
                removed = DeleteEventIdsCore(connection, transaction, account, calendarId, toDelete);
        }

        return (imported, updated, removed);
    }

    private static Dictionary<(string IcalUid, string RecurrenceId), string> LoadEventKeysByUid(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string calendarId
    )
    {
        var map = new Dictionary<(string, string), string>();
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText =
            "SELECT id, ical_uid, recurrence_id FROM events WHERE account_id = $account AND calendar_id = $calendarId";
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            map[(ReadString(reader, "ical_uid"), ReadString(reader, "recurrence_id"))] = ReadString(reader, "id");
        return map;
    }

    private static int DeleteEventIdsCore(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string calendarId,
        string[] ids
    )
    {
        if (ids.Length == 0)
            return 0;
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            DELETE FROM events
            WHERE account_id = $account
              AND calendar_id = $calendarId
              AND id IN (SELECT value FROM json_each($ids))
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        cmd.AddValue("$ids", JsonSerializer.Serialize(ids));
        return cmd.ExecuteNonQuery();
    }

    private static CalendarEventRecord InsertEventCore(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string calendarId,
        string eventId,
        PreparedEventDraft draft,
        string remoteHref,
        string remoteEtag,
        string requestId,
        DateTimeOffset now
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO events (
                id, account_id, calendar_id, ical_uid, recurrence_id, summary, description,
                location, uri, all_day, approximate, start_utc, end_utc, start_date, end_date, time_zone,
                recurrence_rule, exception_times_json, confirmation, categories_json, priority,
                remote_href, remote_etag, request_id, created_utc, updated_utc
            ) VALUES (
                $id, $account, $calendarId, $uid, $recId, $summary, $desc,
                $location, $uri, $allDay, COALESCE($approximate, 0), $startUtc, $endUtc, $startDate, $endDate, $tz,
                $rrule, $exTimes, $confirm, $categories, $priority,
                $href, $etag, $request, $now, $now
            )
            """;
        BindEventFields(cmd, draft);
        cmd.AddValue(IdParam, eventId);
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        cmd.AddValue("$href", remoteHref);
        cmd.AddValue("$etag", remoteEtag);
        cmd.AddValue("$request", NullableText(requestId));
        cmd.AddValue(NowParam, FormatUtc(now));
        try
        {
            cmd.ExecuteNonQuery();
        }
        catch (DbException error)
        {
            throw CalendarException.AlreadyExists(
                "EVENT_EXISTS",
                $"An event with the same ID or UID already exists in this calendar: {error.Message}"
            );
        }

        return ReadEventByIdCore(connection, transaction, account, calendarId, eventId)!;
    }

    private static void UpdateEventRow(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string calendarId,
        string eventId,
        PreparedEventDraft draft,
        string? remoteHref,
        string? remoteEtag,
        DateTimeOffset now
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            UPDATE events
            SET ical_uid = $uid,
                recurrence_id = $recId,
                summary = $summary,
                description = $desc,
                location = $location,
                uri = $uri,
                all_day = $allDay,
                approximate = COALESCE($approximate, approximate),
                start_utc = $startUtc,
                end_utc = $endUtc,
                start_date = $startDate,
                end_date = $endDate,
                time_zone = $tz,
                recurrence_rule = $rrule,
                exception_times_json = $exTimes,
                confirmation = $confirm,
                categories_json = $categories,
                priority = $priority,
                remote_href = COALESCE($href, remote_href),
                remote_etag = COALESCE($etag, remote_etag),
                updated_utc = $now
            WHERE account_id = $account AND calendar_id = $calendarId AND id = $id
            """;
        BindEventFields(cmd, draft);
        cmd.AddValue("$href", (object?)remoteHref ?? DBNull.Value);
        cmd.AddValue("$etag", (object?)remoteEtag ?? DBNull.Value);
        cmd.AddValue(NowParam, FormatUtc(now));
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        cmd.AddValue(IdParam, eventId);
        cmd.ExecuteNonQuery();
    }

    private static void BindEventFields(DbCommand cmd, PreparedEventDraft draft)
    {
        cmd.AddValue("$uid", draft.IcalUid);
        cmd.AddValue("$recId", draft.RecurrenceId);
        cmd.AddValue("$summary", draft.Summary);
        cmd.AddValue(DescParam, draft.Description);
        cmd.AddValue("$location", draft.Location);
        cmd.AddValue("$uri", draft.Uri);
        cmd.AddValue("$allDay", draft.AllDay ? 1 : 0);
        cmd.AddValue("$approximate", draft.Approximate is { } approx ? Convert.ToInt32(approx) : DBNull.Value);
        cmd.AddValue("$startUtc", draft.StartTime is { } s ? FormatUtc(s) : DBNull.Value);
        cmd.AddValue("$endUtc", draft.EndTime is { } e ? FormatUtc(e) : DBNull.Value);
        cmd.AddValue("$startDate", draft.StartDate is { } sd ? CalendarSemantics.FormatIsoDate(sd) : DBNull.Value);
        cmd.AddValue("$endDate", draft.EndDate is { } ed ? CalendarSemantics.FormatIsoDate(ed) : DBNull.Value);
        cmd.AddValue("$tz", draft.TimeZone);
        cmd.AddValue("$rrule", draft.RecurrenceRule);
        cmd.AddValue("$exTimes", SerializeTimestampList(draft.ExceptionTimes));
        cmd.AddValue("$confirm", (int)draft.Confirmation);
        cmd.AddValue("$categories", JsonSerializer.Serialize(draft.Categories, JsonOptions));
        cmd.AddValue("$priority", draft.Priority);
    }

    private static CalendarEventRecord? ReadEventByIdCore(
        DbConnection connection,
        DbTransaction? transaction,
        string account,
        string calendarId,
        string eventId
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"""
            SELECT {EventSelectColumns}
            FROM events
            WHERE account_id = $account AND calendar_id = $calendarId AND id = $id
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        cmd.AddValue(IdParam, eventId);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadEventRow(reader) : null;
    }

    private static CalendarEventRecord? FindEventByRequestId(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string calendarId,
        string requestId
    )
    {
        if (string.IsNullOrEmpty(requestId))
            return null;
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"""
            SELECT {EventSelectColumns}
            FROM events
            WHERE account_id = $account AND calendar_id = $calendarId AND request_id = $request
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        cmd.AddValue("$request", requestId);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadEventRow(reader) : null;
    }

    private static List<CalendarEventRecord> ReadEventList(DbCommand cmd)
    {
        using var reader = cmd.ExecuteReader();
        var list = new List<CalendarEventRecord>();
        while (reader.Read())
            list.Add(ReadEventRow(reader));
        return list;
    }

    private static CalendarEventRecord ReadEventRow(DbDataReader reader) =>
        new(
            Id: ReadString(reader, "id"),
            AccountId: ReadString(reader, "account_id"),
            CalendarId: ReadString(reader, "calendar_id"),
            IcalUid: ReadString(reader, "ical_uid"),
            RecurrenceId: ReadString(reader, "recurrence_id"),
            Summary: ReadString(reader, "summary"),
            Description: ReadString(reader, "description"),
            Location: ReadString(reader, "location"),
            Uri: ReadString(reader, "uri"),
            AllDay: ReadInt(reader, "all_day") != 0,
            Approximate: ReadInt(reader, "approximate") != 0,
            StartTime: ReadNullableUtc(reader, "start_utc"),
            EndTime: ReadNullableUtc(reader, "end_utc"),
            StartDate: ReadNullableDate(reader, "start_date"),
            EndDate: ReadNullableDate(reader, "end_date"),
            TimeZone: ReadString(reader, "time_zone"),
            RecurrenceRule: ReadString(reader, "recurrence_rule"),
            ExceptionTimes: DeserializeTimestampList(ReadString(reader, "exception_times_json")),
            Confirmation: (CalendarEventConfirmation)ReadInt(reader, "confirmation"),
            Categories: DeserializeStringList(ReadString(reader, "categories_json")),
            Priority: ReadInt(reader, "priority"),
            RemoteHref: ReadString(reader, "remote_href"),
            RemoteEtag: ReadString(reader, "remote_etag"),
            CreatedAt: ParseUtc(ReadString(reader, "created_utc")),
            UpdatedAt: ParseUtc(ReadString(reader, "updated_utc"))
        );

    private static void ValidatePluginSpec(PluginCalendarSpec spec)
    {
        if (string.IsNullOrWhiteSpace(spec.OwnerPluginId))
            throw CalendarException.InvalidArgument("MISSING_PLUGIN_ID", "owner_plugin_id is required.");
        if (string.IsNullOrWhiteSpace(spec.ExternalCalendarKey))
            throw CalendarException.InvalidArgument("MISSING_CALENDAR_KEY", "external_calendar_key is required.");
        if (string.IsNullOrWhiteSpace(spec.DisplayName))
            throw CalendarException.InvalidArgument("MISSING_DISPLAY_NAME", "display_name is required.");
    }

    // iCalendar carries no precision hint. Keep the workspace value on a timed event refresh.
    private static PreparedEventDraft PrepareIcsDraft(PluginCalendarEventDraft draft)
    {
        var prepared = PrepareDraft(draft);
        return prepared with { Approximate = prepared.AllDay ? false : null };
    }

    private static PreparedEventDraft PrepareDraft(PluginCalendarEventDraft draft)
    {
        var summary = draft.Summary?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(summary))
            throw CalendarException.InvalidArgument("MISSING_SUMMARY", "Event summary is required.");
        var uid = string.IsNullOrWhiteSpace(draft.Uid) ? Guid.NewGuid().ToString("D") : draft.Uid.Trim();
        var (allDay, startTime, endTime, startDate, endDate) = CalendarSemantics.NormalizeEventBounds(
            draft.AllDay,
            draft.StartTime,
            draft.EndTime,
            draft.StartDate,
            draft.EndDate
        );
        var timeZone = CalendarSemantics.NormalizeTimeZoneId(draft.TimeZone);
        var rrule = CalendarSemantics.ValidateRecurrenceRule(draft.RecurrenceRule);
        var priority = CalendarSemantics.ValidatePriority(draft.Priority);
        var confirm = Enum.IsDefined(draft.Confirmation) ? draft.Confirmation : CalendarEventConfirmation.Confirmed;
        var categories = (draft.Categories ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var exceptions = (draft.ExceptionTimes ?? []).Select(t => t.ToUniversalTime()).ToArray();

        return new(
            IcalUid: uid,
            RecurrenceId: draft.RecurrenceId?.Trim() ?? string.Empty,
            Summary: summary,
            Description: draft.Description ?? string.Empty,
            Location: draft.Location ?? string.Empty,
            Uri: draft.Uri?.Trim() ?? string.Empty,
            AllDay: allDay,
            Approximate: !allDay && draft.Approximate,
            StartTime: startTime,
            EndTime: endTime,
            StartDate: startDate,
            EndDate: endDate,
            TimeZone: timeZone,
            RecurrenceRule: rrule,
            ExceptionTimes: exceptions,
            Confirmation: confirm,
            Categories: categories,
            Priority: priority
        );
    }

    private sealed record PreparedEventDraft(
        string IcalUid,
        string RecurrenceId,
        string Summary,
        string Description,
        string Location,
        string Uri,
        bool AllDay,
        bool? Approximate,
        DateTimeOffset? StartTime,
        DateTimeOffset? EndTime,
        DateOnly? StartDate,
        DateOnly? EndDate,
        string TimeZone,
        string RecurrenceRule,
        IReadOnlyList<DateTimeOffset> ExceptionTimes,
        CalendarEventConfirmation Confirmation,
        IReadOnlyList<string> Categories,
        int Priority
    );
}
