using System.Data.Common;
using System.Text.Json;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed partial class CalendarStore
{
    private const string EventSelectColumns = """
        id, account_id, calendar_id, ical_uid, recurrence_id, summary, description,
        location, uri, all_day, start_utc, end_utc, start_date, end_date, time_zone,
        recurrence_rule, exception_times_json, confirmation, categories_json, priority,
        semantic_kind, importance, badge, owner_plugin_id, target_data_type, target_key,
        target_route_uri, attributes_json, remote_href, remote_etag, created_utc, updated_utc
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

        return submissions.Write(database, (connection, transaction) =>
        {
            var account = access.Account;
            access.Require(CalendarUri(account, calendarId), AccessMode.Read | AccessMode.Write);
            var calendar = ReadCalendarByIdCore(connection, transaction, account, calendarId)
                ?? throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);
            if (!allowReadOnlyCalendar && !calendar.IsEditableByUser)
                throw CalendarException.FailedPrecondition(
                    CalendarReadOnlyReason,
                    "Events in read-only calendars cannot be created directly."
                );

            if (FindEventByRequestId(connection, transaction, account, calendarId, normalizedRequestId) is { } existing)
            {
                if (!string.Equals(existing.Summary, prepared.Summary, StringComparison.Ordinal))
                    throw CalendarException.InvalidArgument(
                        "REQUEST_ID_REUSED",
                        "The request ID was already used for a different event."
                    );
                return new BusinessChange<CalendarEventRecord>(existing, [existing.Reference], []);
            }

            var id = string.IsNullOrEmpty(normalizedEventId) ? Guid.NewGuid().ToString("D") : normalizedEventId;
            var now = DateTimeOffset.UtcNow;
            var inserted = InsertEventCore(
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
            var (objects, relations) = BuildEventChangeMetadata(calendar, [inserted]);
            return new BusinessChange<CalendarEventRecord>(inserted, objects, relations);
        });
    }

    public IReadOnlyList<CalendarEventRecord> ListEvents(
        string calendarId,
        string afterId = "",
        long count = long.MaxValue
    )
    {
        var account = access.Account;
        access.Require(CalendarUri(account, calendarId), AccessMode.Read);
        using var connection = database.Open();
        if (ReadCalendarByIdCore(connection, null, account, calendarId) is null)
            throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);

        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT {EventSelectColumns}
            FROM {eventsTable}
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
        var account = access.Account;
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT {EventSelectColumns}
            FROM {eventsTable}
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
        var account = access.Account;
        access.Require(CalendarUri(account, calendarId), AccessMode.Read);
        using var connection = database.Open();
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
        return submissions.Write(database, (connection, transaction) =>
        {
            var account = access.Account;
            access.Require(CalendarUri(account, calendarId), AccessMode.Read | AccessMode.Write);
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
            UpdateEventRow(connection, transaction, account, calendarId, eventId, prepared, nextHref, nextEtag, now);

            var updated = ReadEventByIdCore(connection, transaction, account, calendarId, eventId)!;
            var (objects, relations) = BuildEventChangeMetadata(calendar, [updated]);
            return new BusinessChange<CalendarEventRecord>(updated, objects, relations);
        });
    }

    public void DeleteEvent(string calendarId, string eventId, bool allowReadOnlyCalendar = false)
    {
        var account = access.Account;
        access.Require(CalendarUri(account, calendarId), AccessMode.Read | AccessMode.Write);
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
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
            $"DELETE FROM {eventsTable} WHERE account_id = $account AND calendar_id = $calendarId AND id = $id";
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        cmd.AddValue(IdParam, eventId);
        if (cmd.ExecuteNonQuery() == 0)
            throw CalendarException.NotFound("EVENT_NOT_FOUND", "The calendar event does not exist.");
        transaction.Commit();
    }

    public (CalendarRecord Calendar, int Imported, int Updated, int Removed) ImportIcsIntoLocalCalendar(
        string calendarId,
        ParsedIcsCalendar parsed,
        bool replaceExisting
    )
    {
        var preparedEvents = parsed.Events.Select(PrepareDraft).ToArray();
        return submissions.Write(database, (connection, transaction) =>
        {
            var account = access.Account;
            access.Require(CalendarUri(account, calendarId), AccessMode.Read | AccessMode.Write);
            var calendar = ReadCalendarByIdCore(connection, transaction, account, calendarId)
                ?? throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);
            if (calendar.SourceKind != CalendarSourceKind.Local)
                throw CalendarException.FailedPrecondition(
                    CalendarReadOnlyReason,
                    "Only local calendars accept direct .ics imports."
                );

            var (imported, updated, removed, savedEvents) = ReconcileEventsByUidCore(
                connection,
                transaction,
                account,
                calendarId,
                preparedEvents,
                pruneMissing: replaceExisting,
                overrideOwnerPluginId: null
            );
            var refreshed = ReadCalendarByIdCore(connection, transaction, account, calendarId)!;
            var (objects, relations) = BuildEventChangeMetadata(refreshed, savedEvents);
            return new BusinessChange<(CalendarRecord, int, int, int)>(
                (refreshed, imported, updated, removed),
                objects,
                relations
            );
        });
    }

    public SubscriptionApplyResult ApplySubscriptionSnapshot(string calendarId, ParsedIcsCalendar parsed)
    {
        var preparedEvents = parsed.Events.Select(PrepareDraft).ToArray();
        return submissions.Write(database, (connection, transaction) =>
        {
            var account = access.Account;
            access.Require(CalendarUri(account, calendarId), AccessMode.Read | AccessMode.Write);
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
                updateCal.CommandText = $"""
                    UPDATE {calendarsTable}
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

            var (imported, updated, removed, savedEvents) = ReconcileEventsByUidCore(
                connection,
                transaction,
                account,
                calendarId,
                preparedEvents,
                pruneMissing: true,
                overrideOwnerPluginId: null
            );
            var refreshed = ReadCalendarByIdCore(connection, transaction, account, calendarId)!;
            var (objects, relations) = BuildEventChangeMetadata(refreshed, savedEvents);
            return new BusinessChange<SubscriptionApplyResult>(
                new(calendarId, imported + updated, removed),
                objects,
                relations
            );
        });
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

        return submissions.Write(database, (connection, transaction) =>
        {
            access.Require(CalendarCollectionUri, AccessMode.Read | AccessMode.Write);
            var account = access.Account;
            var record = EnsurePluginCalendarCore(
                connection,
                transaction,
                account,
                spec,
                normalizedTz,
                normalizedColor,
                localizedJson
            );
            return new BusinessChange<CalendarRecord>(record, [record.Reference], []);
        });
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

        return submissions.Write(database, (connection, transaction) =>
        {
            access.Require(CalendarCollectionUri, AccessMode.Read | AccessMode.Write);
            var account = access.Account;
            var calendar = EnsurePluginCalendarCore(
                connection,
                transaction,
                account,
                batch.Calendar,
                normalizedTz,
                normalizedColor,
                localizedJson
            );
            var (imported, updated, removed, savedEvents) = ReconcileEventsByUidCore(
                connection,
                transaction,
                account,
                calendar.Id,
                preparedEvents,
                pruneMissing: batch.PruneMissingEvents,
                overrideOwnerPluginId: batch.Calendar.OwnerPluginId.Trim()
            );
            var now = DateTimeOffset.UtcNow;
            using (var touch = connection.CreateCommand())
            {
                touch.Transaction = transaction;
                touch.CommandText = $"""
                    UPDATE {calendarsTable}
                    SET last_sync_utc = $now, last_sync_error = '', updated_utc = $now
                    WHERE account_id = $account AND id = $id
                    """;
                touch.AddValue(NowParam, FormatUtc(now));
                touch.AddValue(AccountParam, account);
                touch.AddValue(IdParam, calendar.Id);
                touch.ExecuteNonQuery();
            }

            var (objects, relations) = BuildEventChangeMetadata(calendar, savedEvents);
            return new BusinessChange<CalendarSyncResult>(
                new(calendar.Id, imported + updated, removed),
                objects,
                relations
            );
        });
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

        access.Require(CalendarCollectionUri, AccessMode.Read | AccessMode.Write);
        var account = access.Account;
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        var calendar = FindPluginCalendar(connection, transaction, account, pluginId, calendarKey);
        if (calendar is null)
            return 0;

        access.Require(CalendarUri(account, calendar.Id), AccessMode.Read | AccessMode.Write);
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"""
            DELETE FROM {eventsTable}
            WHERE account_id = $account
              AND calendar_id = $calendarId
              AND ical_uid IN (SELECT value FROM json_each($uids))
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendar.Id);
        cmd.AddValue("$uids", JsonSerializer.Serialize(uids));
        var deleted = cmd.ExecuteNonQuery();
        transaction.Commit();
        return deleted;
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
            access.Require(CalendarUri(account, existing.Id), AccessMode.Read | AccessMode.Write);
            using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = $"""
                UPDATE {calendarsTable}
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
        insert.CommandText = $"""
            INSERT INTO {calendarsTable} (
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

    private CalendarRecord? FindPluginCalendar(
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
            FROM {calendarsTable} c
            WHERE c.account_id = $account AND c.owner_plugin_id = $pluginId AND c.external_calendar_key = $calendarKey
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue("$pluginId", pluginId);
        cmd.AddValue("$calendarKey", calendarKey);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadCalendarRow(reader) : null;
    }

    private (int Imported, int Updated, int Removed, List<CalendarEventRecord> Saved) ReconcileEventsByUidCore(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string calendarId,
        PreparedEventDraft[] drafts,
        bool pruneMissing,
        string? overrideOwnerPluginId
    )
    {
        var existingByKey = LoadEventKeysByUid(connection, transaction, account, calendarId);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var saved = new List<CalendarEventRecord>(drafts.Length);
        var now = DateTimeOffset.UtcNow;
        var imported = 0;
        var updated = 0;

        foreach (var raw in drafts)
        {
            var draft = overrideOwnerPluginId is not null ? raw with { OwnerPluginId = overrideOwnerPluginId } : raw;
            var key = (draft.IcalUid, draft.RecurrenceId);
            if (existingByKey.TryGetValue(key, out var existingId))
            {
                UpdateEventRow(connection, transaction, account, calendarId, existingId, draft, null, null, now);
                seenIds.Add(existingId);
                updated++;
                saved.Add(ReadEventByIdCore(connection, transaction, account, calendarId, existingId)!);
            }
            else
            {
                var id = Guid.NewGuid().ToString("D");
                var created = InsertEventCore(connection, transaction, account, calendarId, id, draft, "", "", "", now);
                existingByKey[key] = id;
                seenIds.Add(id);
                imported++;
                saved.Add(created);
            }
        }

        var removed = 0;
        if (pruneMissing)
        {
            var toDelete = existingByKey.Values.Where(id => !seenIds.Contains(id)).ToArray();
            if (toDelete.Length > 0)
                removed = DeleteEventIdsCore(connection, transaction, account, calendarId, toDelete);
        }

        return (imported, updated, removed, saved);
    }

    private Dictionary<(string IcalUid, string RecurrenceId), string> LoadEventKeysByUid(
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
            $"SELECT id, ical_uid, recurrence_id FROM {eventsTable} WHERE account_id = $account AND calendar_id = $calendarId";
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            map[(ReadString(reader, "ical_uid"), ReadString(reader, "recurrence_id"))] = ReadString(reader, "id");
        return map;
    }

    private int DeleteEventIdsCore(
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
        cmd.CommandText = $"""
            DELETE FROM {eventsTable}
            WHERE account_id = $account
              AND calendar_id = $calendarId
              AND id IN (SELECT value FROM json_each($ids))
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        cmd.AddValue("$ids", JsonSerializer.Serialize(ids));
        return cmd.ExecuteNonQuery();
    }

    private CalendarEventRecord InsertEventCore(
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
        cmd.CommandText = $"""
            INSERT INTO {eventsTable} (
                id, account_id, calendar_id, ical_uid, recurrence_id, summary, description,
                location, uri, all_day, start_utc, end_utc, start_date, end_date, time_zone,
                recurrence_rule, exception_times_json, confirmation, categories_json, priority,
                semantic_kind, importance, badge, owner_plugin_id, target_data_type, target_key,
                target_route_uri, attributes_json, remote_href, remote_etag, request_id,
                created_utc, updated_utc
            ) VALUES (
                $id, $account, $calendarId, $uid, $recId, $summary, $desc,
                $location, $uri, $allDay, $startUtc, $endUtc, $startDate, $endDate, $tz,
                $rrule, $exTimes, $confirm, $categories, $priority,
                $kind, $importance, $badge, $pluginId, $targetType, $targetKey,
                $targetRoute, $attrs, $href, $etag, $request,
                $now, $now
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

    private void UpdateEventRow(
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
        cmd.CommandText = $"""
            UPDATE {eventsTable}
            SET ical_uid = $uid,
                recurrence_id = $recId,
                summary = $summary,
                description = $desc,
                location = $location,
                uri = $uri,
                all_day = $allDay,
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
                semantic_kind = $kind,
                importance = $importance,
                badge = $badge,
                owner_plugin_id = $pluginId,
                target_data_type = $targetType,
                target_key = $targetKey,
                target_route_uri = $targetRoute,
                attributes_json = $attrs,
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
        cmd.AddValue("$kind", (int)draft.SemanticKind);
        cmd.AddValue("$importance", (int)draft.Importance);
        cmd.AddValue("$badge", draft.Badge);
        cmd.AddValue("$pluginId", draft.OwnerPluginId);
        cmd.AddValue("$targetType", draft.Target?.DataType ?? string.Empty);
        cmd.AddValue("$targetKey", draft.Target?.Key ?? string.Empty);
        cmd.AddValue("$targetRoute", draft.Target?.RouteUri ?? string.Empty);
        cmd.AddValue("$attrs", JsonSerializer.Serialize(draft.Attributes, JsonOptions));
    }

    private CalendarEventRecord? ReadEventByIdCore(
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
            FROM {eventsTable}
            WHERE account_id = $account AND calendar_id = $calendarId AND id = $id
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, calendarId);
        cmd.AddValue(IdParam, eventId);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadEventRow(reader) : null;
    }

    private CalendarEventRecord? FindEventByRequestId(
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
            FROM {eventsTable}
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

    private static CalendarEventRecord ReadEventRow(DbDataReader reader)
    {
        var targetType = ReadString(reader, "target_data_type");
        var targetKey = ReadString(reader, "target_key");
        var targetRoute = ReadString(reader, "target_route_uri");
        PluginEventTarget? target =
            !string.IsNullOrEmpty(targetType) || !string.IsNullOrEmpty(targetKey) || !string.IsNullOrEmpty(targetRoute)
                ? new(targetType, targetKey, targetRoute)
                : null;

        return new(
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
            SemanticKind: (CalendarEventKind)ReadInt(reader, "semantic_kind"),
            Importance: (CalendarEventImportance)ReadInt(reader, "importance"),
            Badge: ReadString(reader, "badge"),
            OwnerPluginId: ReadString(reader, "owner_plugin_id"),
            Target: target,
            Attributes: DeserializeMap(ReadString(reader, "attributes_json")),
            RemoteHref: ReadString(reader, "remote_href"),
            RemoteEtag: ReadString(reader, "remote_etag"),
            CreatedAt: ParseUtc(ReadString(reader, "created_utc")),
            UpdatedAt: ParseUtc(ReadString(reader, "updated_utc"))
        );
    }

    private static (List<DataReference> Objects, List<DataRelation> Relations) BuildEventChangeMetadata(
        CalendarRecord calendar,
        List<CalendarEventRecord> events
    )
    {
        var objects = new List<DataReference>(events.Count + 1) { calendar.Reference };
        var relations = new List<DataRelation>(events.Count);
        foreach (var ev in events)
        {
            objects.Add(ev.Reference);
            relations.Add(new(calendar.Reference, ev.Reference, "contains"));
            if (ev.Target is { DataType.Length: > 0, Key.Length: > 0 } target)
            {
                var targetRef = new DataReference(target.DataType, target.Key, calendar.AccountId);
                objects.Add(targetRef);
                relations.Add(new(ev.Reference, targetRef, "references"));
            }
        }
        return (objects, relations);
    }

    private static void ValidatePluginSpec(PluginCalendarSpec spec)
    {
        if (string.IsNullOrWhiteSpace(spec.OwnerPluginId))
            throw CalendarException.InvalidArgument("MISSING_PLUGIN_ID", "owner_plugin_id is required.");
        if (string.IsNullOrWhiteSpace(spec.ExternalCalendarKey))
            throw CalendarException.InvalidArgument("MISSING_CALENDAR_KEY", "external_calendar_key is required.");
        if (string.IsNullOrWhiteSpace(spec.DisplayName))
            throw CalendarException.InvalidArgument("MISSING_DISPLAY_NAME", "display_name is required.");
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
        var (importance, priority) = CalendarSemantics.NormalizeImportanceAndPriority(draft.Importance, draft.Priority);
        var kind = Enum.IsDefined(draft.SemanticKind) ? draft.SemanticKind : CalendarEventKind.Schedule;
        var confirm = Enum.IsDefined(draft.Confirmation) ? draft.Confirmation : CalendarEventConfirmation.Confirmed;
        var categories = (draft.Categories ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var attributes = draft.Attributes is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(draft.Attributes, StringComparer.Ordinal);
        var exceptions = (draft.ExceptionTimes ?? []).Select(t => t.ToUniversalTime()).ToArray();

        return new(
            IcalUid: uid,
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
            ExceptionTimes: exceptions,
            Confirmation: confirm,
            Categories: categories,
            Priority: priority,
            SemanticKind: kind,
            Importance: importance,
            Badge: draft.Badge?.Trim() ?? string.Empty,
            OwnerPluginId: draft.OwnerPluginId?.Trim() ?? string.Empty,
            Target: draft.Target,
            Attributes: attributes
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
        DateTimeOffset? StartTime,
        DateTimeOffset? EndTime,
        DateOnly? StartDate,
        DateOnly? EndDate,
        string TimeZone,
        string RecurrenceRule,
        IReadOnlyList<DateTimeOffset> ExceptionTimes,
        CalendarEventConfirmation Confirmation,
        IReadOnlyList<string> Categories,
        int Priority,
        CalendarEventKind SemanticKind,
        CalendarEventImportance Importance,
        string Badge,
        string OwnerPluginId,
        PluginEventTarget? Target,
        IReadOnlyDictionary<string, string> Attributes
    );
}
