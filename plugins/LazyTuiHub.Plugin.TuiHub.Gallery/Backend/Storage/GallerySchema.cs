using LazyTuiHub.Dao;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal static class GallerySchema
{
    private const string ObservationsName = "observations";
    private const string AssetsName = "assets";

    internal static MigrationStep Create(PluginDb db) =>
        MigrationStep.Sql("20261214_01_gallery", BuildCoreSql(db) + "\n" + BuildMetadataSql(db));

    private static string BuildCoreSql(PluginDb db)
    {
        var connections = db.Table("connections");
        var items = db.Table("items");
        var assets = db.Table(AssetsName);
        var assetsItemIdx = db.Index(AssetsName, "item_order");
        var assetsMd5Idx = db.Index(AssetsName, "md5");

        return $"""
            CREATE TABLE {connections} (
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
            CREATE TABLE {items} (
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
            CREATE TABLE {assets} (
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
            CREATE INDEX {assetsItemIdx} ON {assets}(account, item_id, page_index);
            CREATE INDEX {assetsMd5Idx} ON {assets}(account, md5);
            """;
    }

    private static string BuildMetadataSql(PluginDb db)
    {
        var observations = db.Table(ObservationsName);
        var sources = db.Table("sources");
        var overrides = db.Table("overrides");
        var obsItemIdx = db.Index(ObservationsName, "item");
        var obsAssetIdx = db.Index(ObservationsName, "asset");
        var obsProviderIdx = db.Index(ObservationsName, "provider_ext");
        var obsMd5Idx = db.Index(ObservationsName, "content_md5");

        return $"""
            CREATE TABLE {observations} (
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
            CREATE INDEX {obsItemIdx} ON {observations}(account, item_id);
            CREATE INDEX {obsAssetIdx} ON {observations}(account, asset_id);
            CREATE INDEX {obsProviderIdx} ON {observations}(account, provider, external_id);
            CREATE INDEX {obsMd5Idx} ON {observations}(account, content_md5);
            CREATE TABLE {sources} (
                account TEXT NOT NULL,
                item_id TEXT NOT NULL,
                provider TEXT NOT NULL,
                external_id TEXT NOT NULL,
                metadata_json TEXT NOT NULL,
                imported_at TEXT NOT NULL,
                PRIMARY KEY(account, item_id, provider)
            );
            CREATE TABLE {overrides} (
                account TEXT NOT NULL,
                item_id TEXT NOT NULL,
                field TEXT NOT NULL,
                value_json TEXT NOT NULL,
                PRIMARY KEY(account, item_id, field)
            );
            """;
    }
}
