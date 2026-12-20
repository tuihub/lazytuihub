---
status: proposed
category: architecture
---
# MVP storage, DAO access, and data migrations

English | [中文](2026-11-17-mvp-storage-dao.zh.md)

## Effective contract and boundaries

This Note defines the single-database SQLite baseline, readable namespace conventions, built-in DAO primitives, explicit retention, and independent per-owner migrations across [framework](2026-11-17-mvp-framework.en.md), [trusted plugins](2026-11-17-mvp-plugins.en.md), [account identity](2026-11-19-mvp-account-identity.en.md), [coordination](2026-11-19-mvp-coordination.en.md), and [configuration and portable delivery](2026-12-19-configuration-and-portable-delivery.en.md).

- **Single-database SQLite baseline (`workspace.db`)**: Workspace location is configured via the consolidated `workspace` directory setting (`CLI > required config.toml > compile-time portable defaults`; [configuration & delivery](2026-12-19-configuration-and-portable-delivery.en.md)), placing `workspace.db`, `keys/`, `plugins/`, `plugin-data/`, and `catalogs/` inside `<workspace>/`. The framework directly owns pooled `Microsoft.Data.Sqlite` access to `workspace.db` (`Pooling = true`, `PRAGMA journal_mode = WAL`, `PRAGMA synchronous = NORMAL`, `PRAGMA busy_timeout = 5000`, `PRAGMA foreign_keys = OFF`, with explicit `SqliteConnection.ClearPool` on shutdown and maintenance hooks).
- **Retiring multi-backend DAO ceremony**: SQLite is the sole first-party workspace storage engine. The target contract retires the three-mode multi-backend broker (`DaoRegistry`, `DaoMode`, `DaoCapability`, `DaoRequirement`), the separate `Storage.Sqlite` wrapper plugin, UTF-8 hex identifier encoding (`DaoNames`), and the unconsumed global `DataCatalog` (`data_objects` / `data_relations` co-transaction binding). Plugins accessing external data sources (such as read-only upstream `.sqlite` catalogs) manage those drivers directly.
- **Full-trust ownership convention**: Under the single-process full-trust model ([trusted plugins](2026-11-17-mvp-plugins.en.md)), refraining from touching framework `_sys_*` tables or another plugin's tables is an architectural ownership convention expressed by the standalone public SDK surface—[LazyTuiHub.Sdk](../../src/LazyTuiHub.Sdk/Storage/) defines `IPluginStorage`, `IPluginDb`, `IUserKvStore`, `IPluginKvStore`, `ISqliteFtsIndex`, and migration/DAO value types while `workspace.db`, `SqliteDatabase`, and `SchemaMigrator` stay host-internal and `PluginRegistration` exposes only scoped plugin storage interfaces and `PluginDataDirectory`—without proxy `DbConnection` wrappers or SQL AST policing.

### Shared multi-user tables, naming, and zero physical foreign keys

- **Readable deterministic prefixes**: Framework metadata reserves `_sys_*` (`_sys_migrations`, `_sys_kv`, `_sys_retention`, `_sys_receipts`, `_sys_plugin_catalog`, `_sys_access_users`, `_sys_access_devices`, `_sys_access_sessions`, `_sys_access_grants`). Plugin domain tables, views, and indexes use validated readable ASCII prefixes `p_<publisher>_<name>__<table>` (enforcing `^[a-z][a-z0-9_]{0,63}$` on logical names; all runtime values and FTS5 queries stay parameterized).
- **Shared tables across accounts**: All accounts share the same physical tables inside `workspace.db` rather than splitting into per-account `.db` files. This avoids `O(Users * Plugins)` small-file proliferation and keeps cross-account sharing (`UriGrant`), deduplicated upstream fetching, and global background scheduling single-query simple.
- **Aggregate-root ownership & zero physical `FOREIGN KEY` constraints**:
  - Physical SQL `FOREIGN KEY` constraints are intentionally disabled (`PRAGMA foreign_keys = OFF`).
  - Omitting physical foreign keys avoids cross-plugin or host-plugin schema coupling inside `workspace.db`, eliminates SQLite's `INSERT OR REPLACE` (`DELETE` + `INSERT`) cascading data-loss trap, aligns with FTS5 virtual tables (which cannot participate in SQL foreign keys), and unlocks **100% transactional SQLite DDL (including table rebuilds) inside `BEGIN IMMEDIATE ... COMMIT`**.
  - Root aggregate tables carry a globally unique primary key (`id`) plus an indexed `account_id`; child tables reference single-column logical parent IDs (`calendar_id`, `game_id`) and enforce integrity atomically inside Store write transactions instead of threading multi-column `(account_id, ...)` composite keys across every child table.

### Built-in storage primitives and explicit retention

| Primitive | Contract & responsibility |
| --- | --- |
| Scoped KV (`IUserKvStore` / `IPluginKvStore`) | Backed by `_sys_kv(plugin_id, account_id, collection, key, value_json, updated_at, expires_at)`. `UserKv` binds `account_id` and checks collection URI ACL automatically from ambient `IResourceAccess` (no manual `account + "/"` prefixes or full-table deserialization); `PluginKv` uses `account_id = ""` for account-independent state. Supports single-key `Get` / `Put` / `Keep` / `Delete`, indexed prefix listing/pagination, and millisecond `expires_at` (`null` = permanent). |
| Scoped relational & FTS5 (`IPluginDb` / `ISqliteFtsIndex`) | Verifies collection `IResourceAccess` (`Read` / `Write`) before opening a pooled connection, exposes `CurrentAccount` (plus explicit cross-account scope opt-in for authorized sharing and schedulers), lightweight parameter/row mapping helpers, optional transactional idempotency receipts (`_sys_receipts`), and FTS5 indexing/search helpers. |
| Explicit retention & uninstall purge | Business tables never expire implicitly; only explicitly registered retention targets are cleaned by the host's built-in periodic cleaner (continuing while the owner plugin is disabled/missing, with persistent `dao pause` / `dao resume` and per-target diagnostics). Deterministic `p_<publisher>_<name>__*` prefixes plus zero physical foreign keys let the host purge an uninstalled plugin's tables, `_sys_kv`, and `_sys_migrations` atomically even when its DLL is absent. |

### Independent per-owner migrations

```sql
CREATE TABLE _sys_migrations (
    owner_id     TEXT NOT NULL,
    migration_id TEXT NOT NULL,
    checksum     TEXT NOT NULL,
    applied_at   TEXT NOT NULL,
    duration_ms  INTEGER NOT NULL,
    PRIMARY KEY (owner_id, migration_id)
);
```

- **Per-owner migration tracks**: `owner_id` tracks `"host"` and each `<pluginId>` independently inside `workspace.db`. Unbounded sortable string `migration_id`s (e.g., `"20261213_01_init"`) avoid 4-byte `PRAGMA user_version` limits and parallel-branch integer collisions, running `Registered \ Applied` in lexical `migration_id` order.
- **SQL, code, and repeatable steps**: Immutable versioned steps support pure `Sql` (SHA-256 `checksum` verified) and `Code` (`Action<SqliteConnection, SqliteTransaction>` for historical data transformations). Flyway-style `Repeatable` definitions (such as SQL views like `observations` or FTS triggers) are keyed by `(owner_id, repeatable_id)` and re-applied automatically whenever their checksum changes.
- **Cold-start order, backup, and single-plugin fault isolation**: Cold start migrates `"host"` first, then active plugins in topological `requires` order before tasks, workflows, or endpoints start; long-disabled plugins catch up across skipped versions upon re-enablement. Whenever any track has pending migrations, the host first takes one online `BackupDatabase` snapshot (`workspace.pre-migrate.db.bak`). Each migration step runs atomically inside `BEGIN IMMEDIATE ... COMMIT`; on execution failure, checksum mismatch, or unknown future `migration_id` (downgraded DLL), SQLite rolls back **only that plugin's transaction** and `PluginRuntime` isolates **only that plugin** as `failed` or `blocked` while the host and remaining plugins start normally.

## Key design trade-offs

- **Local-only DAO vs multi-node Workflow**: DAO stays strictly in-process local SQLite on the workspace host—never a remote SQL/RPC proxy. Multi-node device IO, remote network fetching, and automatic placement of DAO-affiliated nodes belong exclusively to the Workflow execution layer ([framework](2026-11-17-mvp-framework.en.md) · [coordination](2026-11-19-mvp-coordination.en.md)).
- **Single `workspace.db` without physical FKs over per-user DBs or rigid FKs**: Keeps workspace backup atomic (`BackupDatabase` / `VACUUM INTO`), avoids small-file explosion, preserves single-query multi-user features, and guarantees transactional DDL rollback for independent plugin upgrades.
- **Thin built-in primitives over heavy ORMs or multi-backend brokers**: Removes unused abstraction indirection and code-generated migration snapshots while eliminating repetitive `account_id`, `DataReader`, and retention boilerplate.

## Open and target scope

The single-database SQLite baseline, unified `_sys_*` host tables (`_sys_migrations`, `_sys_kv`, `_sys_receipts`, `_sys_retention`, `_sys_plugin_catalog`, `_sys_access_*`), retired `pipelines` persistence, and scoped `IPluginStorage` contracts live across [SDK storage contracts](../../src/LazyTuiHub.Sdk/Storage/), [LazyTuiHub.Dao](../../src/LazyTuiHub.Dao/), and [Framework storage](../../src/LazyTuiHub.Framework/Storage/), with `Rss`, `Articles`, `Calendar`, and `Games` migrated to readable prefixes and independent tracks.
