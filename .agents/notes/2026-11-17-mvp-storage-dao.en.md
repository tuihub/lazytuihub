---
status: proposed
category: architecture
---
# MVP storage, DAO access, and data retention

English | [中文](2026-11-17-mvp-storage-dao.zh.md)

## Effective contract and boundaries

This Note defines multi-backend DAO access modes, plugin namespaces, workspace transactions, and explicit retention across [framework](2026-11-17-mvp-framework.en.md), [plugins](2026-11-17-mvp-plugins.en.md), [account identity](2026-11-19-mvp-account-identity.en.md), and [.NET toolchain and release delivery](2026-12-12-dotnet-toolchain-delivery.en.md).

- **Workspace path & isolation**: Local builds and local Release packages require an explicit `--database` path or `database` setting; `keys/` and default plugin paths follow the workspace directory, while only CI releases may default to per-user app-data ([delivery policy](2026-12-12-dotnet-toolchain-delivery.en.md)).
- **Account & plugin ownership**: Plugin IDs namespace physical tables, while records inside tables are scoped by trusted account ID across all three DAO modes (reads, writes, listings, FTS5, and relations preserve account isolation). Plugins own their schemas with no MVP migration or legacy compatibility promise.

### Three DAO access modes

| Mode | Consumer contract | Portability & requirement boundary |
| --- | --- | --- |
| Portable (`Portable`) | Uniform cross-backend contracts (e.g., `IRecordDao` key/JSON records with optional TTL: `CreateTable`, `Put`, `Read`, `Keep`, `DeleteExpired`). | Consumers depend only on the shared contract; public contracts in [LazyTuiHub.Dao](../../src/LazyTuiHub.Dao/) carry zero SQLite driver references. |
| Backend-specific (`BackendSpecific`) | Specialized wrapper preserving backend semantics (e.g., SQLite FTS5 tokenization/ranking). | Consumers declare the exact specialized contract; a generic label like "full-text search" never implies equivalent behavior across engines. |
| Native (`Native`) | Direct connection/client/handle (`IConnectionSource`) for custom SQL, DDL, or indexes. | Consumers declare backend/instance requirements and dispose native connections; framework manages binding lifecycle only. |

Plugins may mix modes freely. Providers advertise `DaoCapability(Mode, Contract, Instance, Backend)` and consumers declare `DaoRequirement` during `Configure`, retrieving bound tools via `DaoScope.Get`. Binding is independent of manifest order (SQLite advertises FTS5 only after a temporary FTS5 table probe succeeds). Concrete `DaoTable(namespace, name)` targets are passed per call—never requiring upfront table registration.

### Namespaces, transactions, and retention

- **Identifier safety**: `DaoNames` UTF-8 hex-encodes namespace and table name with fixed prefixes/separators, preserving Unicode and case distinctions while limiting dynamic SQL identifiers to safe hex strings; values and search queries stay parameterized ([SQLite naming](https://www.sqlite.org/lang_naming.html)).
- **Atomic workspace transactions**: [SqliteDatabase](../../src/LazyTuiHub.Framework/Storage/SqliteDatabase.cs) keeps minimal framework metadata available even when `Storage.Sqlite` is missing. [BusinessStorage](../../src/LazyTuiHub.Framework/Storage/BusinessStorage.cs) commits business changes and framework relationship registration in one transaction when using the shared `workspace` `IConnectionSource` (e.g., [ArticleStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Articles/Backend/ArticleStore.cs) commits article rows, FTS5 updates, and origin relations atomically; [RssStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssStore.cs) and [RssDetails](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssDetails.cs) share the same workspace). SQLite WAL with `ATTACH` does not guarantee cross-database crash atomicity ([SQLite WAL](https://www.sqlite.org/wal.html)).
- **Explicit-only retention**:

| Data role | Ownership and retention boundary |
| --- | --- |
| Framework metadata | Owned exclusively by framework; readable even when providers or business plugins are absent. |
| Business data | Owned by plugins; preserved across disablement/absence with no generic TTL inference. |
| Delegated expiring records | Authorized solely by explicit `PluginRegistration.Retentions`. Shared cleaner (`Storage.Sqlite`, running at startup and every `cleanupInterval`, default 1 min) visits only delegated targets, records last attempt/deletions/error per target, and isolates per-target failures. |
| Runtime state & snapshots | Active queues/groups are in-memory; durable execution inputs and immutable content snapshots are distinct from record TTL. |

- **Record expiry rules**: Records store millisecond absolute `expiresAt` (`null` = permanent; RSS `detailRetention` defaults to unset/permanent and observations omit response bodies). `Put` writes value and expiry; `Read` orders by key, does not renew expiry, and hides expired rows (`expiresAt <= now`) unless diagnostics ask for them; `Keep` clears expiry on undeleted rows; `DeleteExpired` deletes in one statement (`VACUUM` reclamation is separate). `dao pause` / `dao resume` (CLI `--command dao` or Host Settings `ControlService`) persist across restarts. Delegated cleanup continues while the data owner is disabled/missing if the storage provider is active, and pauses cleanly with `unavailable` diagnostics if the provider is missing.

## Key design trade-offs

- **Domain tables over universal KV**: Keep domain schemas, constraints, and FTS5 indexes in plugins rather than flattening complex entities into a single KV store; use `IRecordDao` where key/JSON + TTL actually fits.
- **Data owner vs storage provider separation**: Using a shared template or delegating retention never transfers business ownership to the storage plugin, and automatic retention never substitutes for explicit `cleanup`/`uninstall` hooks.
- **Single-host SQLite vs multi-node**: Each instance accesses local storage; remote work routes through services rather than sharing SQLite WAL across hosts ([coordination](2026-11-19-mvp-coordination.en.md)). Backup/restore must treat database, `keys/`, content, and config as one workspace.
- **No blanket ORM or premature schema migration**: ADO.NET keeps core contracts driver-free while allowing backend-specific SQL; no shared query DSL or prototype migration infrastructure is introduced during MVP.

## Open and target scope

Implemented in [LazyTuiHub.Dao](../../src/LazyTuiHub.Dao/) and [Storage.Sqlite](../../plugins/LazyTuiHub.Plugin.TuiHub.Storage.Sqlite/) and verified by tests covering all three modes, hex identifier safety, expiry visibility, `Keep`, pause persistence, disabled-owner delegated cleanup, missing/restored provider DLLs, and shared FTS/business/catalog rollback. Open items by priority: (1) per-node / multi-instance / remote DAO binding; (2) query/pagination/index toolkit helpers and a second backend verifying portability; (3) execution-input holds, crash-safe hold release, permanent delegation revocation, and batched cleanup budgets; (4) cross-store authoritative commit protocols; (5) immutable content snapshot & location identity; (6) workspace backup/restore and durable runtime state.
