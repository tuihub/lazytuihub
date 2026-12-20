---
status: proposed
category: architecture
---
# MVP decoupled plugin storage, SDK helpers, and host workspace DB

English | [中文](2026-11-17-mvp-storage-dao.zh.md)

## Effective contract and boundaries

This Note defines the host-private `workspace.db` boundary, backend-discriminated plugin storage contracts (SQLite directory now; PostgreSQL per-plugin schema reserved at the interface layer), optional SDK SQLite helpers, and orthogonal plugin lifecycle primitives across [framework](2026-11-17-mvp-framework.en.md), [trusted plugins](2026-11-17-mvp-plugins.en.md), [account identity](2026-11-19-mvp-account-identity.en.md), [coordination](2026-11-19-mvp-coordination.en.md), and [configuration and portable delivery](2026-12-19-configuration-and-portable-delivery.en.md).

- **Host-private `workspace.db` (zero host-managed plugin data)**: Workspace location is configured via the consolidated `workspace` directory setting (`CLI > required config.toml > compile-time portable defaults`; [configuration & delivery](2026-12-19-configuration-and-portable-delivery.en.md)), placing `workspace.db`, `keys/`, `plugins/`, `plugin-data/`, and `catalogs/` inside `<workspace>/`. The host keeps `workspace.db` strictly private for framework metadata (`_sys_migrations`, `_sys_plugin_catalog`, `_sys_access_*`)—never exposing underlying database connections, shared `_sys_kv`, `_sys_receipts`, `_sys_retention`, or managed plugin migration tracks.
- **Backend-discriminated plugin storage (`IPluginStorage`)**: Instead of sharing `workspace.db` under table prefixes, the host hands each plugin an isolated storage target (`PluginRegistration.Storage`), a plugin-scoped space/ACL helper (`PluginRegistration.Access`, `IPluginAccess`), and a local file directory (`PluginRegistration.PluginDataDirectory`):
  - **SQLite deployment (`ISqlitePluginStorage`, implemented in MVP)**: Provides an isolated per-plugin data directory (`<workspace>/plugin-data/<pluginId>`). Plugins own their own database file(s), schema, foreign-key policy, and ORM/DAO choices freely (`Microsoft.Data.Sqlite`, Dapper, linq2db, EF Core, JSON files, etc.).
  - **PostgreSQL deployment (`IPostgreSqlPluginStorage` & `IPostgreSqlStorageHelper`, interface-only reservation)**: Defines the dedicated per-plugin schema contract (`ConnectionString`, `Schema`, and `DbConnection`-based helper interface) in `LazyTuiHub.Sdk` without shipping a PostgreSQL runtime implementation or `Npgsql` dependency in MVP.
- **Single-package SDK layering (`LazyTuiHub.Sdk` + `LazyTuiHub.Sdk.Sqlite`)**: Published as one standalone NuGet package (`LazyTuiHub.Sdk`), separating pure host/storage/access contracts (`LazyTuiHub.Sdk`) from optional SQLite utility helpers (`LazyTuiHub.Sdk.Sqlite`). Because the host already loads `Microsoft.Data.Sqlite`, plugins using the built-in SQLite helpers continue deploying as a single DLL without copying native SQLite binaries.

### Optional SDK SQLite helper toolbox (`LazyTuiHub.Sdk.Sqlite`)

| Helper | Contract & responsibility |
| --- | --- |
| `SqlitePluginStorageExtensions` | `DatabasePath(name)` (rejecting path traversal), `OpenDatabase(name = "data.db", foreignKeys = true)`, `RequireSqlite()`, and `registration.AddSqliteDatabase(migrations, repeatables)` (opens, migrates, disposes on failure, and tracks disposal on host shutdown). |
| `PluginSqliteDatabase` & `SqliteAccessExtensions` | Pooled WAL SQLite wrapper (`PRAGMA journal_mode = WAL`, `synchronous = NORMAL`, `busy_timeout = 5000`, `foreign_keys = ON` by default), `Open` / immediate `Transaction` / `BackupTo` / `ClearPool`, plus optional `IPluginAccess`-checked overloads (`Open(access, ...)`, `OpenScoped(access)`, `Transaction(access, ...)`). |
| `SqliteSchemaMigrator` | Self-contained per-database migration ledger (`_schema_migrations`) supporting immutable `MigrationStep.Sql` (SHA-256 verified), `MigrationStep.Code(DbConnection, DbTransaction)`, Flyway-style `RepeatableMigration`, downgrade/tampering `SchemaCompatibilityException` detection, and automatic `<name>.pre-migrate.db.bak` online snapshots before pending upgrades. |
| `SqliteKvStore`, `SqliteSpaceKvStore` & `SqliteFtsIndex` | Optional local `_kv` table inside the plugin's own `.db` (JSON values, prefix pagination, TTL expiry with `Keep`/`DeleteExpired`, `Scoped(access)` space+ACL wrapper, and transaction-participating `Put` overload) plus prefix-free FTS5 indexing/search (`SqliteFtsIndex.CreateTableSql(tableName)`). |

### Host-only migrations and per-plugin isolation

```sql
CREATE TABLE _sys_migrations (
    migration_id TEXT PRIMARY KEY NOT NULL,
    checksum     TEXT NOT NULL,
    applied_at   TEXT NOT NULL,
    duration_ms  INTEGER NOT NULL
);
```

- **Host-only migration track**: `LazyTuiHub.Dao` composes `PluginSqliteDatabase` and `SqliteSchemaMigrator` against `_sys_migrations` strictly for host schema upgrades (`HostMigrations`), creating `workspace.pre-migrate.db.bak` before pending host migrations.
- **Physical plugin fault isolation**: Each plugin runs its own migrations inside its own database file (e.g., `<workspace>/plugin-data/<pluginId>/data.db`) during `Configure`. Any SQL error rolls back only that plugin's transaction; any `SchemaCompatibilityException` blocks only that plugin while leaving `workspace.db` and sibling plugins completely untouched. No cross-plugin table prefixing (`p_<slug>__*`), global foreign-key suppression, or host retention polling exists.

## Key design trade-offs

- **Physical per-plugin storage isolation over shared-table prefixing**: Eliminates table-name collision guards, forced `PRAGMA foreign_keys = OFF`, `sqlite_master` purge sweeps, and host-side KV retention plumbing while giving third-party plugins unrestricted choice of SQL/ORM/file persistence.
- **Interface-only PostgreSQL reservation without `Npgsql` baggage**: Expressing `IPostgreSqlPluginStorage` and `IPostgreSqlStorageHelper` over `System.Data.Common.DbConnection` prepares the multi-backend boundary cleanly while keeping MVP lean and single-package (`LazyTuiHub.Sdk`).
- **Local-only storage vs multi-node Workflow**: Workspace storage stays strictly on the primary workspace host; cross-node IO and owner-bound placement remain the responsibility of the Workflow layer ([framework](2026-11-17-mvp-framework.en.md) · [coordination](2026-11-19-mvp-coordination.en.md)).

## Open and target scope

The backend-discriminated storage contracts (`IPluginStorage`, `ISqlitePluginStorage`, `IPostgreSqlPluginStorage`, `IPostgreSqlStorageHelper`), plugin-scoped `IPluginAccess`, optional `LazyTuiHub.Sdk.Sqlite` toolbox, and host-private `LazyTuiHub.Dao` live across [SDK storage contracts](../../src/LazyTuiHub.Sdk/Storage/), [SDK SQLite helpers](../../src/LazyTuiHub.Sdk/Sqlite/), [LazyTuiHub.Dao](../../src/LazyTuiHub.Dao/), and [Framework storage](../../src/LazyTuiHub.Framework/Storage/), with `Rss`, `Articles`, `Calendar`, `Gallery`, `Audio`, `Games`, and `DailyJournal` running against isolated per-plugin SQLite databases. Future PostgreSQL runtime support remains open behind the reserved interfaces.
