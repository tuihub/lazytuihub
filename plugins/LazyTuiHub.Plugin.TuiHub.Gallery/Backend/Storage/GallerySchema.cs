using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal static class GallerySchema
{
    private const string CoreSql = """
        CREATE TABLE connections (
            account TEXT NOT NULL,
            id TEXT NOT NULL,
            provider TEXT NOT NULL,
            external_id TEXT NOT NULL,
            local INTEGER NOT NULL DEFAULT 1,
            root_path TEXT NOT NULL DEFAULT '',
            label TEXT NOT NULL,
            credential TEXT NOT NULL DEFAULT '',
            last_synced TEXT,
            PRIMARY KEY(account, id),
            UNIQUE(account, provider, external_id)
        );
        CREATE TABLE items (
            account TEXT NOT NULL,
            id TEXT NOT NULL,
            category TEXT NOT NULL DEFAULT 'Artwork',
            title TEXT NOT NULL,
            creator TEXT NOT NULL DEFAULT '',
            source_uri TEXT NOT NULL DEFAULT '',
            game_id TEXT NOT NULL DEFAULT '',
            game_title TEXT NOT NULL DEFAULT '',
            external_hint TEXT NOT NULL DEFAULT '',
            tags TEXT NOT NULL DEFAULT '[]',
            favorite INTEGER NOT NULL DEFAULT 0,
            rating INTEGER NOT NULL DEFAULT 0,
            notes TEXT NOT NULL DEFAULT '',
            captured_at TEXT,
            created_at TEXT NOT NULL,
            PRIMARY KEY(account, id)
        );
        CREATE TABLE assets (
            account TEXT NOT NULL,
            id TEXT NOT NULL,
            item_id TEXT NOT NULL,
            page_index INTEGER NOT NULL,
            sha256 TEXT NOT NULL,
            md5 TEXT NOT NULL DEFAULT '',
            width INTEGER NOT NULL,
            height INTEGER NOT NULL,
            aspect_bucket TEXT NOT NULL,
            format TEXT NOT NULL,
            size_bytes INTEGER NOT NULL,
            dominant_color TEXT NOT NULL,
            spatial_palette BLOB,
            caption TEXT NOT NULL DEFAULT '',
            captured_at TEXT,
            PRIMARY KEY(account, id),
            UNIQUE(account, sha256)
        );
        CREATE INDEX idx_assets_item_order ON assets(account, item_id, page_index);
        CREATE INDEX idx_assets_md5 ON assets(account, md5);
        """;

    private const string MetadataSql = """
        CREATE TABLE observations (
            account TEXT NOT NULL,
            connection_id TEXT NOT NULL,
            evidence_key TEXT NOT NULL,
            item_id TEXT NOT NULL,
            asset_id TEXT NOT NULL DEFAULT '',
            provider TEXT NOT NULL DEFAULT '',
            external_id TEXT NOT NULL DEFAULT '',
            content_md5 TEXT NOT NULL DEFAULT '',
            device TEXT NOT NULL DEFAULT '',
            path TEXT NOT NULL DEFAULT '',
            file_size INTEGER NOT NULL DEFAULT 0,
            mtime_unix INTEGER NOT NULL DEFAULT 0,
            status TEXT NOT NULL DEFAULT 'local',
            present INTEGER NOT NULL DEFAULT 1,
            PRIMARY KEY(account, connection_id, evidence_key)
        );
        CREATE INDEX idx_observations_item ON observations(account, item_id);
        CREATE INDEX idx_observations_asset ON observations(account, asset_id);
        CREATE INDEX idx_observations_provider_ext ON observations(account, provider, external_id);
        CREATE INDEX idx_observations_content_md5 ON observations(account, content_md5);
        CREATE TABLE sources (
            account TEXT NOT NULL,
            item_id TEXT NOT NULL,
            provider TEXT NOT NULL,
            external_id TEXT NOT NULL,
            metadata_json TEXT NOT NULL,
            imported_at TEXT NOT NULL,
            PRIMARY KEY(account, item_id, provider)
        );
        CREATE TABLE overrides (
            account TEXT NOT NULL,
            item_id TEXT NOT NULL,
            field TEXT NOT NULL,
            value_json TEXT NOT NULL,
            PRIMARY KEY(account, item_id, field)
        );
        """;

    internal static MigrationStep Create() => MigrationStep.Sql("20261214_01_gallery", CoreSql + "\n" + MetadataSql);
}
