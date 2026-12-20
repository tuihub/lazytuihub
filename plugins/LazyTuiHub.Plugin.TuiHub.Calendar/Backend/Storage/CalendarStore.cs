using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed partial class CalendarStore(PluginSqliteDatabase db, IPluginAccess access)
{
    internal const string CalendarsResource = "calendars";
    internal const string ConnectionsResource = "connections";
    private const string AccountParam = "$account";
    private const string IdParam = "$id";
    private const string CalendarIdParam = "$calendarId";
    private const string ConnIdParam = "$connId";
    private const string UpstreamTitleParam = "$upstreamTitle";
    private const string DescParam = "$desc";
    private const string ColorParam = "$color";
    private const string WritableParam = "$writable";
    private const string NowParam = "$now";
    private const string CalendarNotFoundReason = "CALENDAR_NOT_FOUND";
    private const string CalendarNotFoundMessage = "The calendar does not exist.";
    private const string CalendarReadOnlyReason = "CALENDAR_READ_ONLY";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string CurrentSpace => access.CurrentSpace;
    public string CalendarCollectionUri => access.ResourceUriFor(CalendarsResource);
    public string ConnectionsCollectionUri => access.ResourceUriFor(ConnectionsResource);

    public bool CanWriteCalendars() => access.Allows(CalendarsResource, AccessMode.Read | AccessMode.Write);

    public bool CanManageCalendar(string calendarId) =>
        access.Allows(CalendarsResource, AccessMode.Read | AccessMode.Write, calendarId);

    public bool CanManageConnection(string connectionId) =>
        access.Allows(ConnectionsResource, AccessMode.Read | AccessMode.Write, connectionId);

    public CalendarRecord CreateLocalCalendar(
        string? calendarId,
        string displayName,
        string description,
        string color,
        string timeZone,
        bool visible,
        string requestId
    )
    {
        var normalizedId = CalendarSemantics.NormalizeOptionalUuid(calendarId, "INVALID_CALENDAR_ID", "calendar ID");
        var normalizedRequestId = CalendarSemantics.NormalizeRequestId(requestId);
        var normalizedTz = CalendarSemantics.NormalizeTimeZoneId(timeZone);
        var normalizedColor = CalendarSemantics.NormalizeColor(color);
        var title = displayName.Trim();
        if (string.IsNullOrEmpty(title))
            title = "Calendar";

        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var account = access.CurrentSpace;
                if (FindCalendarByRequestId(connection, transaction, account, normalizedRequestId) is { } existing)
                {
                    if (
                        existing.SourceKind != CalendarSourceKind.Local
                        || !string.Equals(existing.UserTitleOverride, title, StringComparison.Ordinal)
                        || !string.Equals(existing.Description, description, StringComparison.Ordinal)
                        || !string.Equals(existing.Color, normalizedColor, StringComparison.Ordinal)
                        || !string.Equals(existing.TimeZone, normalizedTz, StringComparison.Ordinal)
                        || existing.Visible != visible
                        || (
                            !string.IsNullOrEmpty(normalizedId)
                            && !string.Equals(existing.Id, normalizedId, StringComparison.Ordinal)
                        )
                    )
                        throw CalendarException.InvalidArgument(
                            "REQUEST_ID_REUSED",
                            "The request ID was already used for a different calendar."
                        );
                    return existing;
                }

                var id = string.IsNullOrEmpty(normalizedId) ? Guid.NewGuid().ToString("D") : normalizedId;
                var now = DateTimeOffset.UtcNow;
                using var cmd = connection.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText = """
                    INSERT INTO calendars (
                        id, account_id, source_kind, upstream_title, user_title_override,
                        localized_titles_json, description, color, time_zone, visible,
                        request_id, created_utc, updated_utc
                    ) VALUES (
                        $id, $account, $kind, '', $title,
                        '{}', $desc, $color, $tz, $visible,
                        $request, $now, $now
                    ) ON CONFLICT DO NOTHING
                    """;
                cmd.AddValue(IdParam, id);
                cmd.AddValue(AccountParam, account);
                cmd.AddValue("$kind", (int)CalendarSourceKind.Local);
                cmd.AddValue("$title", title);
                cmd.AddValue(DescParam, description);
                cmd.AddValue(ColorParam, normalizedColor);
                cmd.AddValue("$tz", normalizedTz);
                cmd.AddValue("$visible", visible ? 1 : 0);
                cmd.AddValue("$request", NullableText(normalizedRequestId));
                cmd.AddValue(NowParam, FormatUtc(now));
                if (cmd.ExecuteNonQuery() == 0)
                    throw CalendarException.AlreadyExists("CALENDAR_EXISTS", "A calendar with that ID already exists.");

                return ReadCalendarByIdCore(connection, transaction, account, id)!;
            }
        );
    }

    public CalendarRecord SubscribeCalendar(
        Uri subscriptionUri,
        string displayName,
        string color,
        string timeZone,
        string? calendarId,
        string requestId
    )
    {
        var normalizedId = CalendarSemantics.NormalizeOptionalUuid(calendarId, "INVALID_CALENDAR_ID", "calendar ID");
        var normalizedRequestId = CalendarSemantics.NormalizeRequestId(requestId);
        var normalizedTz = CalendarSemantics.NormalizeTimeZoneId(timeZone);
        var normalizedColor = CalendarSemantics.NormalizeColor(color);
        var titleOverride = displayName.Trim();
        var uriText = subscriptionUri.AbsoluteUri;

        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var account = access.CurrentSpace;
                if (FindCalendarByRequestId(connection, transaction, account, normalizedRequestId) is { } existing)
                {
                    if (
                        existing.SourceKind != CalendarSourceKind.Subscription
                        || !string.Equals(existing.SubscriptionUri, uriText, StringComparison.Ordinal)
                        || !string.Equals(existing.UserTitleOverride, titleOverride, StringComparison.Ordinal)
                        || (
                            !string.IsNullOrEmpty(normalizedId)
                            && !string.Equals(existing.Id, normalizedId, StringComparison.Ordinal)
                        )
                    )
                        throw CalendarException.InvalidArgument(
                            "REQUEST_ID_REUSED",
                            "The request ID was already used for a different subscription."
                        );
                    return existing;
                }

                var id = string.IsNullOrEmpty(normalizedId) ? Guid.NewGuid().ToString("D") : normalizedId;
                var now = DateTimeOffset.UtcNow;
                using var cmd = connection.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText = """
                    INSERT INTO calendars (
                        id, account_id, source_kind, upstream_title, user_title_override,
                        localized_titles_json, description, color, time_zone, visible,
                        subscription_uri, request_id, created_utc, updated_utc
                    ) VALUES (
                        $id, $account, $kind, '', $title,
                        '{}', '', $color, $tz, 1,
                        $subUri, $request, $now, $now
                    ) ON CONFLICT DO NOTHING
                    """;
                cmd.AddValue(IdParam, id);
                cmd.AddValue(AccountParam, account);
                cmd.AddValue("$kind", (int)CalendarSourceKind.Subscription);
                cmd.AddValue("$title", titleOverride);
                cmd.AddValue(ColorParam, normalizedColor);
                cmd.AddValue("$tz", normalizedTz);
                cmd.AddValue("$subUri", uriText);
                cmd.AddValue("$request", NullableText(normalizedRequestId));
                cmd.AddValue(NowParam, FormatUtc(now));
                if (cmd.ExecuteNonQuery() == 0)
                    throw CalendarException.AlreadyExists(
                        "SUBSCRIPTION_EXISTS",
                        "A subscription with that ID or URI already exists."
                    );

                return ReadCalendarByIdCore(connection, transaction, account, id)!;
            }
        );
    }

    public IReadOnlyList<CalendarRecord> ListCalendars(CalendarSelection selection)
    {
        var account = access.CurrentSpace;
        var scope = access.ReadScope(CalendarsResource);
        if (scope.IsEmpty)
            return [];

        using var connection = db.OpenScoped(access);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT {CalendarSelectColumns}
            FROM calendars c
            WHERE c.account_id = $account
              AND ($calendarId IS NULL OR c.id = $calendarId)
              AND c.id > $after
              AND ($allowed IS NULL OR c.id IN (SELECT value FROM json_each($allowed)))
              AND ($excluded IS NULL OR c.id NOT IN (SELECT value FROM json_each($excluded)))
            ORDER BY c.id
            LIMIT $count
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(CalendarIdParam, (object?)selection.CalendarId ?? DBNull.Value);
        cmd.AddValue("$after", selection.AfterId);
        cmd.AddValue(
            "$allowed",
            scope.IncludedIds is null ? DBNull.Value : JsonSerializer.Serialize(scope.IncludedIds)
        );
        cmd.AddValue(
            "$excluded",
            scope.ExcludedIds is null ? DBNull.Value : JsonSerializer.Serialize(scope.ExcludedIds)
        );
        cmd.AddValue("$count", selection.Count);
        using var reader = cmd.ExecuteReader();
        var list = new List<CalendarRecord>();
        while (reader.Read())
            list.Add(ReadCalendarRow(reader));
        return list;
    }

    public IReadOnlyList<CalendarRecord> ListSubscriptionCalendars(string? calendarId = null)
    {
        var account = access.CurrentSpace;
        var scope = access.ReadScope(CalendarsResource);
        if (scope.IsEmpty)
            return [];

        using var connection = db.OpenScoped(access);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT {CalendarSelectColumns}
            FROM calendars c
            WHERE c.account_id = $account
              AND c.source_kind = $kind
              AND ($calendarId IS NULL OR c.id = $calendarId)
              AND ($allowed IS NULL OR c.id IN (SELECT value FROM json_each($allowed)))
              AND ($excluded IS NULL OR c.id NOT IN (SELECT value FROM json_each($excluded)))
            ORDER BY c.id
            """;
        cmd.AddValue(AccountParam, account);
        cmd.AddValue("$kind", (int)CalendarSourceKind.Subscription);
        cmd.AddValue(CalendarIdParam, (object?)calendarId ?? DBNull.Value);
        cmd.AddValue(
            "$allowed",
            scope.IncludedIds is null ? DBNull.Value : JsonSerializer.Serialize(scope.IncludedIds)
        );
        cmd.AddValue(
            "$excluded",
            scope.ExcludedIds is null ? DBNull.Value : JsonSerializer.Serialize(scope.ExcludedIds)
        );
        using var reader = cmd.ExecuteReader();
        var list = new List<CalendarRecord>();
        while (reader.Read())
            list.Add(ReadCalendarRow(reader));
        return list;
    }

    public CalendarRecord GetCalendar(string calendarId)
    {
        var account = access.CurrentSpace;
        using var connection = db.Open(access, CalendarsResource, AccessMode.Read, calendarId);
        return ReadCalendarByIdCore(connection, null, account, calendarId)
            ?? throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);
    }

    public CalendarRecord UpdateCalendar(
        string calendarId,
        string? displayName,
        string? description,
        string? color,
        string? timeZone,
        bool? visible
    )
    {
        var account = access.CurrentSpace;
        var normalizedColor = color is not null ? CalendarSemantics.NormalizeColor(color) : null;
        var normalizedTz = timeZone is not null ? CalendarSemantics.NormalizeTimeZoneId(timeZone) : null;

        return db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var current = ReadCalendarByIdCore(connection, transaction, account, calendarId)
                    ?? throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);

                var nextTitleOverride = displayName is not null ? displayName.Trim() : current.UserTitleOverride;
                var nextDescription = description ?? current.Description;
                var nextColor = normalizedColor ?? current.Color;
                var nextTimeZone = normalizedTz ?? current.TimeZone;
                var nextVisible = visible ?? current.Visible;
                var now = DateTimeOffset.UtcNow;

                using var cmd = connection.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText = """
                    UPDATE calendars
                    SET user_title_override = $title,
                        description = $desc,
                        color = $color,
                        time_zone = $tz,
                        visible = $visible,
                        updated_utc = $now
                    WHERE account_id = $account AND id = $id
                    """;
                cmd.AddValue("$title", nextTitleOverride);
                cmd.AddValue(DescParam, nextDescription);
                cmd.AddValue(ColorParam, nextColor);
                cmd.AddValue("$tz", nextTimeZone);
                cmd.AddValue("$visible", nextVisible ? 1 : 0);
                cmd.AddValue(NowParam, FormatUtc(now));
                cmd.AddValue(AccountParam, account);
                cmd.AddValue(IdParam, calendarId);
                cmd.ExecuteNonQuery();

                return ReadCalendarByIdCore(connection, transaction, account, calendarId)!;
            },
            calendarId
        );
    }

    public void DeleteCalendar(string calendarId, bool force)
    {
        var account = access.CurrentSpace;
        db.Transaction(
            access,
            CalendarsResource,
            AccessMode.Read | AccessMode.Write,
            (connection, transaction) =>
            {
                var existing = ReadCalendarByIdCore(connection, transaction, account, calendarId)
                    ?? throw CalendarException.NotFound(CalendarNotFoundReason, CalendarNotFoundMessage);

                if (!force && existing.EventCount > 0)
                    throw CalendarException.FailedPrecondition(
                        "CALENDAR_NOT_EMPTY",
                        "The calendar still contains events. Set force=true to delete the calendar and its events."
                    );

                using (var delEvents = connection.CreateCommand())
                {
                    delEvents.Transaction = transaction;
                    delEvents.CommandText =
                        "DELETE FROM events WHERE account_id = $account AND calendar_id = $calendarId";
                    delEvents.AddValue(AccountParam, account);
                    delEvents.AddValue(CalendarIdParam, calendarId);
                    delEvents.ExecuteNonQuery();
                }
                using (var delCal = connection.CreateCommand())
                {
                    delCal.Transaction = transaction;
                    delCal.CommandText = "DELETE FROM calendars WHERE account_id = $account AND id = $id";
                    delCal.AddValue(AccountParam, account);
                    delCal.AddValue(IdParam, calendarId);
                    delCal.ExecuteNonQuery();
                }
            },
            calendarId
        );
    }

    public void RecordCalendarSyncError(string calendarId, string errorMessage)
    {
        var account = access.CurrentSpace;
        using var connection = db.OpenScoped(access);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE calendars
            SET last_sync_error = $error, updated_utc = $now
            WHERE account_id = $account AND id = $id
            """;
        cmd.AddValue("$error", errorMessage);
        cmd.AddValue(NowParam, FormatUtc(DateTimeOffset.UtcNow));
        cmd.AddValue(AccountParam, account);
        cmd.AddValue(IdParam, calendarId);
        cmd.ExecuteNonQuery();
    }

    private const string CalendarSelectColumns = """
        c.id, c.account_id, c.source_kind, c.upstream_title, c.user_title_override,
        c.localized_titles_json, c.description, c.color, c.time_zone, c.visible,
        c.subscription_uri, c.owner_plugin_id, c.external_calendar_key,
        c.caldav_connection_id, c.remote_uri, c.remote_ctag, c.remote_writable,
        c.last_sync_utc, c.last_sync_error,
        (SELECT COUNT(*) FROM events e WHERE e.account_id = c.account_id AND e.calendar_id = c.id) AS event_count,
        c.created_utc, c.updated_utc
        """;

    private static CalendarRecord? ReadCalendarByIdCore(
        DbConnection connection,
        DbTransaction? transaction,
        string account,
        string calendarId
    ) =>
        QuerySingleByAccountAndId(
            connection,
            transaction,
            $"""
            SELECT {CalendarSelectColumns}
            FROM calendars c
            WHERE c.account_id = $account AND c.id = $id
            """,
            account,
            calendarId,
            ReadCalendarRow
        );

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Callers pass compile-time constant SELECT queries; all runtime values are bound as parameters."
    )]
    private static T? QuerySingleByAccountAndId<T>(
        DbConnection connection,
        DbTransaction? transaction,
        string sql,
        string account,
        string id,
        Func<DbDataReader, T> map
    )
        where T : class
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = sql;
        cmd.AddValues((AccountParam, account), (IdParam, id));
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? map(reader) : null;
    }

    private static CalendarRecord? FindCalendarByRequestId(
        DbConnection connection,
        DbTransaction transaction,
        string account,
        string requestId
    )
    {
        if (string.IsNullOrEmpty(requestId))
            return null;
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText =
            $"SELECT {CalendarSelectColumns} FROM calendars c WHERE c.account_id = $account AND c.request_id = $request";
        cmd.AddValue(AccountParam, account);
        cmd.AddValue("$request", requestId);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadCalendarRow(reader) : null;
    }

    private static CalendarRecord ReadCalendarRow(DbDataReader reader) =>
        new(
            Id: ReadString(reader, "id"),
            AccountId: ReadString(reader, "account_id"),
            SourceKind: (CalendarSourceKind)ReadInt(reader, "source_kind"),
            UpstreamTitle: ReadString(reader, "upstream_title"),
            UserTitleOverride: ReadString(reader, "user_title_override"),
            LocalizedTitles: DeserializeMap(ReadString(reader, "localized_titles_json")),
            Description: ReadString(reader, "description"),
            Color: ReadString(reader, "color"),
            TimeZone: ReadString(reader, "time_zone"),
            Visible: ReadInt(reader, "visible") != 0,
            SubscriptionUri: ReadNullableString(reader, "subscription_uri"),
            OwnerPluginId: ReadNullableString(reader, "owner_plugin_id"),
            ExternalCalendarKey: ReadNullableString(reader, "external_calendar_key"),
            CalDavConnectionId: ReadNullableString(reader, "caldav_connection_id"),
            RemoteUri: ReadNullableString(reader, "remote_uri"),
            RemoteCtag: ReadString(reader, "remote_ctag"),
            RemoteWritable: ReadInt(reader, "remote_writable") != 0,
            LastSyncTime: ReadNullableUtc(reader, "last_sync_utc"),
            LastSyncError: ReadString(reader, "last_sync_error"),
            EventCount: ReadInt(reader, "event_count"),
            CreatedAt: ParseUtc(ReadString(reader, "created_utc")),
            UpdatedAt: ParseUtc(ReadString(reader, "updated_utc"))
        );

    private static string ReadString(DbDataReader reader, string column) => reader.GetString(reader.GetOrdinal(column));

    private static string ReadNullableString(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? string.Empty : reader.GetString(ordinal);
    }

    private static int ReadInt(DbDataReader reader, string column) => reader.GetInt32(reader.GetOrdinal(column));

    private static DateTimeOffset? ReadNullableUtc(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : ParseUtc(reader.GetString(ordinal));
    }

    private static DateOnly? ReadNullableDate(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : CalendarSemantics.ParseIsoDate(reader.GetString(ordinal));
    }

    internal static string CalendarUri(string space, string calendarId) =>
        ResourceUri.InSpace(PluginProject.Id, space, CalendarsResource, calendarId);

    internal static string ConnectionUri(string space, string connectionId) =>
        ResourceUri.InSpace(PluginProject.Id, space, ConnectionsResource, connectionId);

    private static object NullableText(string? value) => string.IsNullOrEmpty(value) ? DBNull.Value : value;

    private static string FormatUtc(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseUtc(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime();

    private static Dictionary<string, string> DeserializeMap(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new Dictionary<string, string>(StringComparer.Ordinal);
        return JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptions)
            ?? new Dictionary<string, string>(StringComparer.Ordinal);
    }

    private static string[] DeserializeStringList(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        return JsonSerializer.Deserialize<string[]>(json, JsonOptions) ?? [];
    }

    private static DateTimeOffset[] DeserializeTimestampList(string json)
    {
        var items = DeserializeStringList(json);
        if (items.Length == 0)
            return [];
        var list = new DateTimeOffset[items.Length];
        for (var i = 0; i < items.Length; i++)
            list[i] = ParseUtc(items[i]);
        return list;
    }

    private static string SerializeTimestampList(IReadOnlyList<DateTimeOffset>? times) =>
        times is null || times.Count == 0
            ? "[]"
            : JsonSerializer.Serialize(times.Select(FormatUtc).ToArray(), JsonOptions);
}
