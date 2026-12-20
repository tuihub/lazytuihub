using System.Data.Common;
using System.Text.Json;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed partial class CalendarStore
{
    private const string CalDavConnectionNotFoundReason = "CALDAV_CONNECTION_NOT_FOUND";
    private const string CalDavConnectionNotFoundMessage = "The CalDAV connection does not exist.";

    public CalDavConnectionRecord CreateCalDavConnection(
        string connectionId,
        string displayName,
        string serverUri,
        string calendarHomeUri,
        CalDavAuthMode authMode,
        string username,
        string protectedSecret
    )
    {
        var account = access.CurrentSpace;
        var now = DateTimeOffset.UtcNow;

        using var connection = db.Open(access, ConnectionsResource, AccessMode.Read | AccessMode.Write);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO caldav_connections (
                id, account_id, display_name, server_uri, calendar_home_uri,
                auth_mode, username, protected_secret, last_sync_utc, last_sync_error,
                created_utc, updated_utc
            ) VALUES (
                $id, $account, $name, $serverUri, $homeUri,
                $authMode, $username, $secret, $now, '',
                $now, $now
            )
            """;
        cmd.AddValue(IdParam, connectionId);
        cmd.AddValue(AccountParam, account);
        cmd.AddValue("$name", displayName);
        cmd.AddValue("$serverUri", serverUri);
        cmd.AddValue("$homeUri", calendarHomeUri);
        cmd.AddValue("$authMode", (int)authMode);
        cmd.AddValue("$username", username);
        cmd.AddValue("$secret", protectedSecret);
        cmd.AddValue(NowParam, FormatUtc(now));
        cmd.ExecuteNonQuery();

        return ReadCalDavConnectionByIdCore(connection, null, account, connectionId)!;
    }

    public IReadOnlyList<CalDavConnectionRecord> ListCalDavConnections(string afterId = "", long count = long.MaxValue)
    {
        var account = access.CurrentSpace;
        var scope = access.ReadScope(ConnectionsResource);
        if (scope.IsEmpty)
            return [];

        using var connection = db.OpenScoped(access);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT {CalDavConnectionSelectColumns}
            FROM caldav_connections conn
            WHERE conn.account_id = $account
              AND conn.id > $after
              AND ($allowed IS NULL OR conn.id IN (SELECT value FROM json_each($allowed)))
              AND ($excluded IS NULL OR conn.id NOT IN (SELECT value FROM json_each($excluded)))
            ORDER BY conn.id
            LIMIT $count
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue("$after", afterId);
        cmd.AddValue(
            "$allowed",
            scope.IncludedIds is null ? DBNull.Value : JsonSerializer.Serialize(scope.IncludedIds)
        );
        cmd.AddValue(
            "$excluded",
            scope.ExcludedIds is null ? DBNull.Value : JsonSerializer.Serialize(scope.ExcludedIds)
        );
        cmd.AddValue("$count", count);
        using var reader = cmd.ExecuteReader();
        var list = new List<CalDavConnectionRecord>();
        while (reader.Read())
            list.Add(ReadCalDavConnectionRow(reader));
        return list;
    }

    public CalDavConnectionRecord GetCalDavConnection(string connectionId)
    {
        var account = access.CurrentSpace;
        using var connection = db.Open(access, ConnectionsResource, AccessMode.Read, connectionId);
        return ReadCalDavConnectionByIdCore(connection, null, account, connectionId)
            ?? throw CalendarException.NotFound(CalDavConnectionNotFoundReason, CalDavConnectionNotFoundMessage);
    }

    public CalendarRecord UpsertCalDavCalendar(string connectionId, CalDavDiscoveredCalendar discovered)
    {
        var normalizedColor = CalendarSemantics.NormalizeColor(discovered.Color);
        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var account = access.CurrentSpace;
                var existing = FindCalDavCalendar(connection, transaction, account, connectionId, discovered.RemoteUri);
                var now = DateTimeOffset.UtcNow;

                if (existing is not null)
                {
                    using var update = connection.CreateCommand();
                    update.Transaction = transaction;
                    update.CommandText = """
                        UPDATE calendars
                        SET upstream_title = $upstreamTitle,
                            description = CASE WHEN description = '' THEN $desc ELSE description END,
                            color = CASE WHEN color = '' THEN $color ELSE color END,
                            remote_writable = $writable,
                            updated_utc = $now
                        WHERE account_id = $account AND id = $id
                        """;
                    update.AddValue(UpstreamTitleParam, discovered.DisplayName);
                    update.AddValue(DescParam, discovered.Description);
                    update.AddValue(ColorParam, normalizedColor);
                    update.AddValue(WritableParam, discovered.Writable ? 1 : 0);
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
                        caldav_connection_id, remote_uri, remote_ctag, remote_writable,
                        created_utc, updated_utc
                    ) VALUES (
                        $id, $account, $kind, $upstreamTitle, '',
                        '{}', $desc, $color, 'UTC', 1,
                        $connId, $remoteUri, '', $writable,
                        $now, $now
                    )
                    """;
                insert.AddValue(IdParam, id);
                insert.AddValue(AccountParam, account);
                insert.AddValue("$kind", (int)CalendarSourceKind.Caldav);
                insert.AddValue(UpstreamTitleParam, discovered.DisplayName);
                insert.AddValue(DescParam, discovered.Description);
                insert.AddValue(ColorParam, normalizedColor);
                insert.AddValue(ConnIdParam, connectionId);
                insert.AddValue("$remoteUri", discovered.RemoteUri);
                insert.AddValue(WritableParam, discovered.Writable ? 1 : 0);
                insert.AddValue(NowParam, FormatUtc(now));
                insert.ExecuteNonQuery();
                return ReadCalendarByIdCore(connection, transaction, account, id)!;
            }
        );
    }

    public (int Upserted, int Removed) ApplyCalDavCalendarSnapshot(
        string calendarId,
        string newCtag,
        string upstreamTitle,
        string description,
        string color,
        bool writable,
        IReadOnlyList<(string RemoteHref, string RemoteEtag, PluginCalendarEventDraft Draft)> upserts,
        IReadOnlyCollection<string> removedRemoteHrefs
    )
    {
        var prepared = upserts
            .Select(item => (item.RemoteHref, item.RemoteEtag, Draft: PrepareIcsDraft(item.Draft)))
            .ToArray();
        var normalizedColor = CalendarSemantics.NormalizeColor(color);

        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var account = access.CurrentSpace;
                if (ReadCalendarByIdCore(connection, transaction, account, calendarId) is null)
                    throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);

                var existingByUid = LoadEventKeysByUid(connection, transaction, account, calendarId);
                var now = DateTimeOffset.UtcNow;

                var removed = DeleteRemovedCalDavEvents(
                    connection,
                    transaction,
                    account,
                    calendarId,
                    removedRemoteHrefs
                );

                foreach (var (href, etag, draft) in prepared)
                {
                    var key = (draft.IcalUid, draft.RecurrenceId);
                    if (existingByUid.TryGetValue(key, out var existingId))
                    {
                        UpdateEventRow(
                            connection,
                            transaction,
                            account,
                            calendarId,
                            existingId,
                            draft,
                            href,
                            etag,
                            now
                        );
                    }
                    else
                    {
                        var id = Guid.NewGuid().ToString("D");
                        _ = InsertEventCore(
                            connection,
                            transaction,
                            account,
                            calendarId,
                            id,
                            draft,
                            href,
                            etag,
                            "",
                            now
                        );
                        existingByUid[key] = id;
                    }
                }

                UpdateCalDavCalendarMetadata(
                    connection,
                    transaction,
                    account,
                    calendarId,
                    upstreamTitle,
                    description,
                    normalizedColor,
                    newCtag,
                    writable,
                    now
                );

                return (prepared.Length, removed);
            },
            calendarId
        );
    }

    private static int DeleteRemovedCalDavEvents(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string calendarId,
        IReadOnlyCollection<string> removedRemoteHrefs
    )
    {
        if (removedRemoteHrefs.Count == 0)
            return 0;
        using var del = connection.CreateCommand();
        del.Transaction = transaction;
        del.CommandText = """
            DELETE FROM events
            WHERE account_id = $account
              AND calendar_id = $calendarId
              AND remote_href IN (SELECT value FROM json_each($hrefs))
            """;
        del.AddValue(AccountParam, account);
        del.AddValue(CalendarIdParam, calendarId);
        del.AddValue("$hrefs", JsonSerializer.Serialize(removedRemoteHrefs));
        return del.ExecuteNonQuery();
    }

    private static void UpdateCalDavCalendarMetadata(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string calendarId,
        string upstreamTitle,
        string description,
        string normalizedColor,
        string newCtag,
        bool writable,
        DateTimeOffset now
    )
    {
        using var updateCal = connection.CreateCommand();
        updateCal.Transaction = transaction;
        updateCal.CommandText = """
            UPDATE calendars
            SET upstream_title = CASE WHEN $upstreamTitle <> '' THEN $upstreamTitle ELSE upstream_title END,
                description = CASE WHEN description = '' AND $desc <> '' THEN $desc ELSE description END,
                color = CASE WHEN color = '' AND $color <> '' THEN $color ELSE color END,
                remote_ctag = $ctag,
                remote_writable = $writable,
                last_sync_utc = $now,
                last_sync_error = '',
                updated_utc = $now
            WHERE account_id = $account AND id = $id
            """;
        updateCal.AddValue(UpstreamTitleParam, upstreamTitle);
        updateCal.AddValue(DescParam, description);
        updateCal.AddValue(ColorParam, normalizedColor);
        updateCal.AddValue("$ctag", newCtag);
        updateCal.AddValue(WritableParam, writable ? 1 : 0);
        updateCal.AddValue(NowParam, FormatUtc(now));
        updateCal.AddValue(AccountParam, account);
        updateCal.AddValue(IdParam, calendarId);
        updateCal.ExecuteNonQuery();
    }

    public void TouchCalDavCalendarSynced(
        string calendarId,
        string ctag,
        string upstreamTitle,
        string color,
        bool writable
    )
    {
        var account = access.CurrentSpace;
        var normalizedColor = CalendarSemantics.NormalizeColor(color);
        var now = DateTimeOffset.UtcNow;
        using var connection = db.OpenScoped(access);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE calendars
            SET upstream_title = CASE WHEN $upstreamTitle <> '' THEN $upstreamTitle ELSE upstream_title END,
                color = CASE WHEN color = '' AND $color <> '' THEN $color ELSE color END,
                remote_ctag = $ctag,
                remote_writable = $writable,
                last_sync_utc = $now,
                last_sync_error = '',
                updated_utc = $now
            WHERE account_id = $account AND id = $id
            """;
        cmd.AddValue(UpstreamTitleParam, upstreamTitle);
        cmd.AddValue(ColorParam, normalizedColor);
        cmd.AddValue("$ctag", ctag);
        cmd.AddValue(WritableParam, writable ? 1 : 0);
        cmd.AddValue(NowParam, FormatUtc(now));
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(IdParam, calendarId);
        cmd.ExecuteNonQuery();
    }

    public void RecordCalDavConnectionSync(string connectionId, string errorMessage)
    {
        var account = access.CurrentSpace;
        var now = DateTimeOffset.UtcNow;
        using var connection = db.OpenScoped(access);
        using var cmd = connection.CreateCommand();
        if (string.IsNullOrEmpty(errorMessage))
        {
            cmd.CommandText = """
                UPDATE caldav_connections
                SET last_sync_utc = $now, last_sync_error = '', updated_utc = $now
                WHERE account_id = $account AND id = $id
                """;
        }
        else
        {
            cmd.CommandText = """
                UPDATE caldav_connections
                SET last_sync_error = $error, updated_utc = $now
                WHERE account_id = $account AND id = $id
                """;
        }
        cmd.AddValue(NowParam, FormatUtc(now));
        cmd.AddValue("$error", errorMessage);
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(IdParam, connectionId);
        cmd.ExecuteNonQuery();
    }

    public (int DeletedCalendars, int PreservedCalendars) DisconnectCalDavConnection(
        string connectionId,
        bool deleteCalendars
    )
    {
        var account = access.CurrentSpace;
        return db.Transaction(
            access,
            ConnectionsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                if (ReadCalDavConnectionByIdCore(connection, transaction, account, connectionId) is null)
                    throw CalendarException.NotFound(CalDavConnectionNotFoundReason, CalDavConnectionNotFoundMessage);

                var attachedIds = new List<string>();
                using (var select = connection.CreateCommand())
                {
                    select.Transaction = transaction;
                    select.CommandText =
                        "SELECT id FROM calendars WHERE account_id = $account AND caldav_connection_id = $connId";
                    select.AddValue(AccountParam, account);
                    select.AddValue(ConnIdParam, connectionId);
                    using var reader = select.ExecuteReader();
                    while (reader.Read())
                        attachedIds.Add(ReadString(reader, "id"));
                }

                int deletedCount = 0;
                int preservedCount = 0;

                if (deleteCalendars)
                {
                    foreach (var calendarId in attachedIds)
                        access.Require(CalendarsResource, AccessMode.Read | AccessMode.Write, calendarId);
                    if (attachedIds.Count > 0)
                    {
                        using (var delEvents = connection.CreateCommand())
                        {
                            delEvents.Transaction = transaction;
                            delEvents.CommandText = """
                                DELETE FROM events
                                WHERE account_id = $account
                                  AND calendar_id IN (SELECT value FROM json_each($ids))
                                """;
                            delEvents.AddValue(AccountParam, account);
                            delEvents.AddValue("$ids", JsonSerializer.Serialize(attachedIds));
                            delEvents.ExecuteNonQuery();
                        }
                        using (var delCals = connection.CreateCommand())
                        {
                            delCals.Transaction = transaction;
                            delCals.CommandText = """
                                DELETE FROM calendars
                                WHERE account_id = $account
                                  AND id IN (SELECT value FROM json_each($ids))
                                """;
                            delCals.AddValue(AccountParam, account);
                            delCals.AddValue("$ids", JsonSerializer.Serialize(attachedIds));
                            deletedCount = delCals.ExecuteNonQuery();
                        }
                    }
                }
                else
                {
                    using var detach = connection.CreateCommand();
                    detach.Transaction = transaction;
                    detach.CommandText = """
                        UPDATE calendars
                        SET caldav_connection_id = NULL,
                            remote_writable = 0,
                            updated_utc = $now
                        WHERE account_id = $account AND caldav_connection_id = $connId
                        """;
                    detach.AddValue(NowParam, FormatUtc(DateTimeOffset.UtcNow));
                    detach.AddValue(AccountParam, account);
                    detach.AddValue(ConnIdParam, connectionId);
                    preservedCount = detach.ExecuteNonQuery();
                }

                using (var delConn = connection.CreateCommand())
                {
                    delConn.Transaction = transaction;
                    delConn.CommandText = "DELETE FROM caldav_connections WHERE account_id = $account AND id = $id";
                    delConn.AddValue(AccountParam, account);
                    delConn.AddValue(IdParam, connectionId);
                    delConn.ExecuteNonQuery();
                }

                return (deletedCount, preservedCount);
            },
            connectionId
        );
    }

    private const string CalDavConnectionSelectColumns = """
        conn.id, conn.account_id, conn.display_name, conn.server_uri, conn.calendar_home_uri,
        conn.auth_mode, conn.username, conn.protected_secret, conn.last_sync_utc, conn.last_sync_error,
        (SELECT COUNT(*) FROM calendars c WHERE c.account_id = conn.account_id AND c.caldav_connection_id = conn.id) AS calendar_count,
        conn.created_utc, conn.updated_utc
        """;

    private static CalDavConnectionRecord? ReadCalDavConnectionByIdCore(
        DbConnection connection,
        DbTransaction? transaction,
        string account,
        string connectionId
    ) =>
        QuerySingleByAccountAndId(
            connection,
            transaction,
            $"""
            SELECT {CalDavConnectionSelectColumns}
            FROM caldav_connections conn
            WHERE conn.account_id = $account AND conn.id = $id
            """,
            account,
            connectionId,
            ReadCalDavConnectionRow
        );

    private static CalendarRecord? FindCalDavCalendar(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string connectionId,
        string remoteUri
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"""
            SELECT {CalendarSelectColumns}
            FROM calendars c
            WHERE c.account_id = $account AND c.caldav_connection_id = $connId AND c.remote_uri = $remoteUri
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(ConnIdParam, connectionId);
        cmd.AddValue("$remoteUri", remoteUri);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadCalendarRow(reader) : null;
    }

    private static CalDavConnectionRecord ReadCalDavConnectionRow(DbDataReader reader)
    {
        var authMode = (CalDavAuthMode)ReadInt(reader, "auth_mode");
        var syncTime = ReadNullableUtc(reader, "last_sync_utc");
        var count = ReadInt(reader, "calendar_count");
        var created = ParseUtc(ReadString(reader, "created_utc"));
        var updated = ParseUtc(ReadString(reader, "updated_utc"));
        return new(
            ReadString(reader, "id"),
            ReadString(reader, "account_id"),
            ReadString(reader, "display_name"),
            ReadString(reader, "server_uri"),
            ReadString(reader, "calendar_home_uri"),
            authMode,
            ReadString(reader, "username"),
            ReadString(reader, "protected_secret"),
            syncTime,
            ReadString(reader, "last_sync_error"),
            count,
            created,
            updated
        );
    }
}
