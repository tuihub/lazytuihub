using LazyTuiHub.Dao;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal static class CalendarSchema
{
    internal const string CalendarsKey = "calendars";
    internal const string EventsKey = "events";
    internal const string ConnectionsKey = "caldav_connections";

    public static IReadOnlyList<MigrationStep> Migrations(PluginDb db) =>
        [
            MigrationStep.Sql(
                "20261213_01_calendar",
                string.Join(Environment.NewLine, CalendarsSql(db), EventsSql(db), ConnectionsSql(db))
            ),
        ];

    private static string CalendarsSql(PluginDb db)
    {
        var calendars = db.Table(CalendarsKey);
        var subIdx = db.Index(CalendarsKey, "by_sub_uri");
        var pluginIdx = db.Index(CalendarsKey, "by_plugin_key");
        var calDavIdx = db.Index(CalendarsKey, "by_caldav_uri");
        return $$"""
            CREATE TABLE {{calendars}} (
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
            CREATE UNIQUE INDEX {{subIdx}}
                ON {{calendars}}(account_id, subscription_uri)
                WHERE subscription_uri IS NOT NULL;
            CREATE UNIQUE INDEX {{pluginIdx}}
                ON {{calendars}}(account_id, owner_plugin_id, external_calendar_key)
                WHERE owner_plugin_id IS NOT NULL AND external_calendar_key IS NOT NULL;
            CREATE UNIQUE INDEX {{calDavIdx}}
                ON {{calendars}}(account_id, caldav_connection_id, remote_uri)
                WHERE caldav_connection_id IS NOT NULL AND remote_uri IS NOT NULL;
            """;
    }

    private static string EventsSql(PluginDb db)
    {
        var events = db.Table(EventsKey);
        var calendarIdx = db.Index(EventsKey, "by_calendar");
        var hrefIdx = db.Index(EventsKey, "by_href");
        return $$"""
            CREATE TABLE {{events}} (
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
                approximate INTEGER NOT NULL DEFAULT 0,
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
                remote_href TEXT NOT NULL DEFAULT '',
                remote_etag TEXT NOT NULL DEFAULT '',
                request_id TEXT,
                created_utc TEXT NOT NULL,
                updated_utc TEXT NOT NULL,
                PRIMARY KEY(account_id, id),
                UNIQUE(account_id, calendar_id, ical_uid, recurrence_id),
                UNIQUE(account_id, calendar_id, request_id)
            );
            CREATE INDEX {{calendarIdx}} ON {{events}}(account_id, calendar_id, id);
            CREATE INDEX {{hrefIdx}} ON {{events}}(account_id, calendar_id, remote_href);
            """;
    }

    private static string ConnectionsSql(PluginDb db)
    {
        var connections = db.Table(ConnectionsKey);
        return $$"""
            CREATE TABLE {{connections}} (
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
            """;
    }
}
