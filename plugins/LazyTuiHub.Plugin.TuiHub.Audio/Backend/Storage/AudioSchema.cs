using LazyTuiHub.Dao;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal static class AudioSchema
{
    private const string ObservationsName = "observations";
    private const string WorksName = "works";

    internal static MigrationStep Create(PluginDb db) =>
        MigrationStep.Sql("20261214_01_audio", BuildCoreTablesSql(db) + "\n" + BuildMetadataTablesSql(db));

    private static string BuildCoreTablesSql(PluginDb db)
    {
        var connections = db.Table("connections");
        var works = db.Table(WorksName);
        var observations = db.Table(ObservationsName);
        var tracks = db.Table("tracks");
        var worksFpIdx = db.Index(WorksName, "fingerprint");
        var obsWorkIdx = db.Index(ObservationsName, "work");
        var obsProvIdx = db.Index(ObservationsName, "provider_ext");
        var tracksWorkIdx = db.Index("tracks", "work_order");

        return $"""
            CREATE TABLE {connections} (
                account TEXT NOT NULL, id TEXT NOT NULL, provider TEXT NOT NULL, external_id TEXT NOT NULL,
                local INTEGER NOT NULL DEFAULT 1, root_path TEXT NOT NULL DEFAULT '',
                label TEXT NOT NULL, credential TEXT NOT NULL DEFAULT '', last_synced TEXT,
                PRIMARY KEY(account, id), UNIQUE(account, provider, external_id)
            );
            CREATE TABLE {works} (
                account TEXT NOT NULL, id TEXT NOT NULL, fingerprint TEXT NOT NULL DEFAULT '',
                category TEXT NOT NULL DEFAULT 'Audio', title TEXT NOT NULL, alt_title TEXT NOT NULL DEFAULT '',
                release_code TEXT NOT NULL DEFAULT '', circle TEXT NOT NULL DEFAULT '',
                composer TEXT NOT NULL DEFAULT '', voice_actors TEXT NOT NULL DEFAULT '[]',
                release_date TEXT NOT NULL DEFAULT '', tags TEXT NOT NULL DEFAULT '[]',
                game_id TEXT NOT NULL DEFAULT '', game_title TEXT NOT NULL DEFAULT '',
                favorite INTEGER NOT NULL DEFAULT 0, rating INTEGER NOT NULL DEFAULT 0,
                preferred_variant TEXT NOT NULL DEFAULT 'default', notes TEXT NOT NULL DEFAULT '',
                cover_path TEXT NOT NULL DEFAULT '', created_at TEXT NOT NULL,
                PRIMARY KEY(account, id)
            );
            CREATE INDEX {worksFpIdx} ON {works}(account, fingerprint);
            CREATE TABLE {observations} (
                account TEXT NOT NULL, connection_id TEXT NOT NULL, evidence_key TEXT NOT NULL,
                work_id TEXT NOT NULL, local INTEGER NOT NULL DEFAULT 1,
                provider TEXT NOT NULL DEFAULT '', external_id TEXT NOT NULL DEFAULT '',
                root_path TEXT NOT NULL DEFAULT '', status TEXT NOT NULL DEFAULT 'local',
                present INTEGER NOT NULL DEFAULT 1,
                PRIMARY KEY(account, connection_id, evidence_key)
            );
            CREATE INDEX {obsWorkIdx} ON {observations}(account, work_id);
            CREATE INDEX {obsProvIdx} ON {observations}(account, provider, external_id);
            CREATE TABLE {tracks} (
                account TEXT NOT NULL, id TEXT NOT NULL, work_id TEXT NOT NULL, variant_key TEXT NOT NULL,
                disc_number INTEGER NOT NULL, track_number INTEGER NOT NULL, title TEXT NOT NULL,
                artist TEXT NOT NULL DEFAULT '', format TEXT NOT NULL, bitrate_kbps INTEGER NOT NULL DEFAULT 0,
                sample_rate_hz INTEGER NOT NULL DEFAULT 0, lossless INTEGER NOT NULL DEFAULT 0,
                duration_ms INTEGER NOT NULL DEFAULT 0, is_cue_virtual INTEGER NOT NULL DEFAULT 0,
                start_offset_ms INTEGER NOT NULL DEFAULT 0, end_offset_ms INTEGER NOT NULL DEFAULT 0,
                file_path TEXT NOT NULL, script_attachment_id TEXT NOT NULL DEFAULT '',
                PRIMARY KEY(account, id)
            );
            CREATE INDEX {tracksWorkIdx} ON {tracks}(account, work_id, variant_key, disc_number, track_number);
            """;
    }

    private static string BuildMetadataTablesSql(PluginDb db)
    {
        var attachments = db.Table("attachments");
        var sources = db.Table("sources");
        var overrides = db.Table("overrides");
        var progress = db.Table("progress");
        var playlists = db.Table("playlists");
        var attachWorkIdx = db.Index("attachments", "work");

        return $"""
            CREATE TABLE {attachments} (
                account TEXT NOT NULL, id TEXT NOT NULL, work_id TEXT NOT NULL, kind TEXT NOT NULL,
                title TEXT NOT NULL, format TEXT NOT NULL, track_id TEXT NOT NULL DEFAULT '',
                size_bytes INTEGER NOT NULL DEFAULT 0, file_path TEXT NOT NULL,
                PRIMARY KEY(account, id)
            );
            CREATE INDEX {attachWorkIdx} ON {attachments}(account, work_id);
            CREATE TABLE {sources} (
                account TEXT NOT NULL, work_id TEXT NOT NULL, provider_id TEXT NOT NULL,
                external_id TEXT NOT NULL, metadata TEXT NOT NULL, imported_at TEXT NOT NULL,
                PRIMARY KEY(account, work_id, provider_id)
            );
            CREATE TABLE {overrides} (
                account TEXT NOT NULL, work_id TEXT NOT NULL, field TEXT NOT NULL,
                value_json TEXT NOT NULL,
                PRIMARY KEY(account, work_id, field)
            );
            CREATE TABLE {progress} (
                account TEXT NOT NULL, work_id TEXT NOT NULL, track_id TEXT NOT NULL,
                variant_key TEXT NOT NULL, position_ms INTEGER NOT NULL DEFAULT 0,
                completed INTEGER NOT NULL DEFAULT 0, last_played_at TEXT NOT NULL,
                PRIMARY KEY(account, work_id)
            );
            CREATE TABLE {playlists} (
                account TEXT NOT NULL, id TEXT NOT NULL, name TEXT NOT NULL,
                description TEXT NOT NULL DEFAULT '', track_ids TEXT NOT NULL DEFAULT '[]',
                updated_at TEXT NOT NULL,
                PRIMARY KEY(account, id)
            );
            """;
    }
}
