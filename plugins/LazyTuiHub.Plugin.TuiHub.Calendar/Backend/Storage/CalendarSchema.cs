using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using LazyTuiHub.Dao;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "All interpolated table/index identifiers come from hexadecimal DaoNames."
)]
[SuppressMessage(
    "Major Code Smell",
    "S2077:Formatting SQL queries is security-sensitive",
    Justification = "Interpolated identifiers are generated from fixed prefixes and hexadecimal encoding."
)]
internal static class CalendarSchema
{
    private const string CalendarsKey = "calendars";
    private const string EventsKey = "events";
    private const string ConnectionsKey = "caldav_connections";

    public static (string Calendars, string Events, string CalDavConnections) Initialize(
        IConnectionSource database,
        DaoScope daos
    )
    {
        var calendars = DaoNames.Table(daos.Table(CalendarsKey));
        var events = DaoNames.Table(daos.Table(EventsKey));
        var connections = DaoNames.Table(daos.Table(ConnectionsKey));

        using var connection = database.Open();
        CreateCalendarsTable(connection, daos, calendars);
        CreateEventsTable(connection, daos, events);
        CreateConnectionsTable(connection, connections);
        return (calendars, events, connections);
    }

    private static void CreateCalendarsTable(DbConnection connection, DaoScope daos, string calendars)
    {
        var subIdx = DaoNames.Index(daos.Table(CalendarsKey), "by_sub_uri");
        var pluginIdx = DaoNames.Index(daos.Table(CalendarsKey), "by_plugin_key");
        var calDavIdx = DaoNames.Index(daos.Table(CalendarsKey), "by_caldav_uri");
        Execute(
            connection,
            $$"""
            CREATE TABLE IF NOT EXISTS {{calendars}} (
                id TEXT NOT NULL,
                account_id TEXT NOT NULL,
                source_kind INTEGER NOT NULL,
                upstream_title TEXT NOT NULL DEFAULT '',
                user_title_override TEXT NOT NULL DEFAULT '',
                localized_titles_json TEXT NOT NULL DEFAULT '{}',
                description TEXT NOT NULL DEFAULT '',
                color TEXT NOT NULL DEFAULT '',
                time_zone TEXT NOT NULL DEFAULT 'UTC',
                visible INTEGER NOT NULL DEFAULT 1,
                subscription_uri TEXT,
                owner_plugin_id TEXT,
                external_calendar_key TEXT,
                caldav_connection_id TEXT,
                remote_uri TEXT,
                remote_ctag TEXT NOT NULL DEFAULT '',
                remote_writable INTEGER NOT NULL DEFAULT 0,
                last_sync_utc TEXT,
                last_sync_error TEXT NOT NULL DEFAULT '',
                request_id TEXT,
                created_utc TEXT NOT NULL,
                updated_utc TEXT NOT NULL,
                PRIMARY KEY(account_id, id),
                UNIQUE(account_id, request_id)
            );
            CREATE UNIQUE INDEX IF NOT EXISTS {{subIdx}}
                ON {{calendars}}(account_id, subscription_uri)
                WHERE subscription_uri IS NOT NULL;
            CREATE UNIQUE INDEX IF NOT EXISTS {{pluginIdx}}
                ON {{calendars}}(account_id, owner_plugin_id, external_calendar_key)
                WHERE owner_plugin_id IS NOT NULL AND external_calendar_key IS NOT NULL;
            CREATE UNIQUE INDEX IF NOT EXISTS {{calDavIdx}}
                ON {{calendars}}(account_id, caldav_connection_id, remote_uri)
                WHERE caldav_connection_id IS NOT NULL AND remote_uri IS NOT NULL;
            """
        );
    }

    private static void CreateEventsTable(DbConnection connection, DaoScope daos, string events)
    {
        var calendarIdx = DaoNames.Index(daos.Table(EventsKey), "by_calendar");
        var hrefIdx = DaoNames.Index(daos.Table(EventsKey), "by_href");
        Execute(
            connection,
            $$"""
            CREATE TABLE IF NOT EXISTS {{events}} (
                id TEXT NOT NULL,
                account_id TEXT NOT NULL,
                calendar_id TEXT NOT NULL,
                ical_uid TEXT NOT NULL,
                recurrence_id TEXT NOT NULL DEFAULT '',
                summary TEXT NOT NULL,
                description TEXT NOT NULL DEFAULT '',
                location TEXT NOT NULL DEFAULT '',
                uri TEXT NOT NULL DEFAULT '',
                all_day INTEGER NOT NULL DEFAULT 0,
                start_utc TEXT,
                end_utc TEXT,
                start_date TEXT,
                end_date TEXT,
                time_zone TEXT NOT NULL DEFAULT 'UTC',
                recurrence_rule TEXT NOT NULL DEFAULT '',
                exception_times_json TEXT NOT NULL DEFAULT '[]',
                confirmation INTEGER NOT NULL DEFAULT 1,
                categories_json TEXT NOT NULL DEFAULT '[]',
                priority INTEGER NOT NULL DEFAULT 0,
                semantic_kind INTEGER NOT NULL DEFAULT 1,
                importance INTEGER NOT NULL DEFAULT 0,
                badge TEXT NOT NULL DEFAULT '',
                owner_plugin_id TEXT NOT NULL DEFAULT '',
                target_data_type TEXT NOT NULL DEFAULT '',
                target_key TEXT NOT NULL DEFAULT '',
                target_route_uri TEXT NOT NULL DEFAULT '',
                attributes_json TEXT NOT NULL DEFAULT '{}',
                remote_href TEXT NOT NULL DEFAULT '',
                remote_etag TEXT NOT NULL DEFAULT '',
                request_id TEXT,
                created_utc TEXT NOT NULL,
                updated_utc TEXT NOT NULL,
                PRIMARY KEY(account_id, id),
                UNIQUE(account_id, calendar_id, ical_uid, recurrence_id),
                UNIQUE(account_id, calendar_id, request_id)
            );
            CREATE INDEX IF NOT EXISTS {{calendarIdx}} ON {{events}}(account_id, calendar_id, id);
            CREATE INDEX IF NOT EXISTS {{hrefIdx}} ON {{events}}(account_id, calendar_id, remote_href);
            """
        );
    }

    private static void CreateConnectionsTable(DbConnection connection, string connections) =>
        Execute(
            connection,
            $$"""
            CREATE TABLE IF NOT EXISTS {{connections}} (
                id TEXT NOT NULL,
                account_id TEXT NOT NULL,
                display_name TEXT NOT NULL DEFAULT '',
                server_uri TEXT NOT NULL,
                calendar_home_uri TEXT NOT NULL,
                auth_mode INTEGER NOT NULL DEFAULT 1,
                username TEXT NOT NULL DEFAULT '',
                protected_secret TEXT NOT NULL,
                last_sync_utc TEXT,
                last_sync_error TEXT NOT NULL DEFAULT '',
                created_utc TEXT NOT NULL,
                updated_utc TEXT NOT NULL,
                PRIMARY KEY(account_id, id)
            );
            """
        );

    private static void Execute(DbConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
