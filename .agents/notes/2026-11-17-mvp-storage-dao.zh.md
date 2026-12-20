---
status: proposed
category: architecture
---
# MVP 解耦插件存储、SDK 辅助工具与宿主私有库

[English](2026-11-17-mvp-storage-dao.en.md) | 中文

## 有效契约与边界

本 Note 定义宿主私有 `workspace.db` 边界、按部署后端区分的插件存储契约（当前落地 SQLite 独立数据目录，PostgreSQL 独立 schema 仅在接口层预留）、可选 SDK SQLite 工具箱以及正交插件生命周期原语，衔接[框架](2026-11-17-mvp-framework.zh.md)、[可信插件](2026-11-17-mvp-plugins.zh.md)、[账户与访问控制](2026-11-19-mvp-account-identity.zh.md)、[多节点协调](2026-11-19-mvp-coordination.zh.md)与[三层配置合并与便携分发](2026-12-19-configuration-and-portable-delivery.zh.md)。

- **宿主私有 `workspace.db`（不代管任何插件数据）**：工作区位置通过统一目录配置项 `workspace` 经三层配置合并提供（`命令行 > 必需的 config.toml > 编译期便携注入`，[配置与交付约定](2026-12-19-configuration-and-portable-delivery.zh.md)），并在 `<workspace>/` 下存放 `workspace.db`、`keys/`、`plugins/`、`plugin-data/` 与 `catalogs/`。宿主将 `workspace.db` 严格私有化，仅存框架元数据（`_sys_migrations`、`_sys_plugin_catalog`、`_sys_access_*`），绝不向插件暴露底层数据库连接，也不代管共享 `_sys_kv`、`_sys_receipts`、`_sys_retention` 或插件迁移轨。
- **按部署后端区分的插件存储契约（`IPluginStorage`）**：不再在 `workspace.db` 中用表前缀混存插件数据，宿主仅向插件注入隔离存储目标（`PluginRegistration.Storage`）、插件作用域空间与权限辅助（`PluginRegistration.Access`，`IPluginAccess`）以及本地文件目录（`PluginRegistration.PluginDataDirectory`）：
  - **SQLite 部署（`ISqlitePluginStorage`，MVP 已实现）**：为每个插件分配独立数据目录（`<workspace>/plugin-data/<pluginId>`）。插件完全自主决定数据库文件、表结构、外键策略及存储技术栈（`Microsoft.Data.Sqlite`、Dapper、linq2db、EF Core、纯 JSON 文件等）。
  - **PostgreSQL 部署（`IPostgreSqlPluginStorage` 与 `IPostgreSqlStorageHelper`，仅接口预留）**：在 `LazyTuiHub.Sdk` 中定义按插件 ID 隔离独立 schema 的接口契约（`ConnectionString`、`Schema` 与基于标准 `DbConnection` 的辅助接口），MVP 暂不提供运行时实现，也不引入 `Npgsql` 依赖。
- **单包 SDK 分层（`LazyTuiHub.Sdk` + `LazyTuiHub.Sdk.Sqlite`）**：以单个独立 NuGet 包（`LazyTuiHub.Sdk`）发布，包内按命名空间分离纯宿主／存储／权限契约（`LazyTuiHub.Sdk`）与可选 SQLite 工具箱（`LazyTuiHub.Sdk.Sqlite`）。由于宿主本身已加载 `Microsoft.Data.Sqlite`，使用内置 SQLite 辅助工具的插件依然保持单 DLL 分发，无需附带原生 SQLite 二进制。

### 可选 SDK SQLite 工具箱（`LazyTuiHub.Sdk.Sqlite`）

| 工具 | 契约与职责边界 |
| --- | --- |
| `SqlitePluginStorageExtensions` | 提供 `DatabasePath(name)`（防路径穿越校验）、`OpenDatabase(name = "data.db", foreignKeys = true)`、`RequireSqlite()` 与 `registration.AddSqliteDatabase(migrations, repeatables)`（建库、迁移、失败自动释放并登记宿主退出时清理）。 |
| `PluginSqliteDatabase` 与 `SqliteAccessExtensions` | 池化 WAL SQLite 封装（`PRAGMA journal_mode = WAL`、`synchronous = NORMAL`、`busy_timeout = 5000`，默认开启 `foreign_keys = ON`），提供 `Open`、立即 `Transaction`、`BackupTo`、`ClearPool`，以及可选的 `IPluginAccess` 权限校验重载（`Open(access, ...)`、`OpenScoped(access)`、`Transaction(access, ...)`）。 |
| `SqliteSchemaMigrator` | 面向单个插件库的自包含迁移账本（`_schema_migrations`），支持不可变 `MigrationStep.Sql`（SHA-256 校验）、`MigrationStep.Code(DbConnection, DbTransaction)`、Flyway 风格 `RepeatableMigration`、降级／篡改 `SchemaCompatibilityException` 阻断，以及待执行升级前的自动在线备份（`<name>.pre-migrate.db.bak`）。 |
| `SqliteKvStore`、`SqliteSpaceKvStore` 与 `SqliteFtsIndex` | 在插件自有 `.db` 内按需建 `_kv` 表（JSON 序列化、前缀分页、TTL 过期与 `Keep`/`DeleteExpired`、`Scoped(access)` 空间权限包装，以及可参与业务事务的 `Put` 重载），外加无前缀的 FTS5 索引与检索辅助（`SqliteFtsIndex.CreateTableSql(tableName)`）。 |

### 宿主独占迁移与单插件物理隔离

```sql
CREATE TABLE _sys_migrations (
    migration_id TEXT PRIMARY KEY NOT NULL,
    checksum     TEXT NOT NULL,
    applied_at   TEXT NOT NULL,
    duration_ms  INTEGER NOT NULL
);
```

- **宿主独占迁移轨**：`LazyTuiHub.Dao` 复用 `PluginSqliteDatabase` 与 `SqliteSchemaMigrator` 仅对 `workspace.db` 的 `_sys_migrations` 执行宿主升级（`HostMigrations`），升级前自动生成 `workspace.pre-migrate.db.bak`。
- **物理级单插件故障隔离**：每个插件在 `Configure` 阶段自行迁移独立数据库文件（如 `<workspace>/plugin-data/<pluginId>/data.db`）。任意 SQL 失败仅回滚该插件自身事务；`SchemaCompatibilityException` 仅将该插件标记为 `blocked`，对 `workspace.db` 与其他插件零影响。彻底消除跨插件表前缀（`p_<slug>__*`）、强制关闭外键与宿主后台保留轮询。

## 关键设计取舍

- **物理按插件隔离优先于单库表前缀共享**：省去表前缀冲突检测、强制 `PRAGMA foreign_keys = OFF`、卸载时扫描 `sqlite_master` 删表以及宿主代管 KV 保留清理，同时赋予第三方插件完全自由的 SQL／ORM／文件持久化选择。
- **零 `Npgsql` 包袱的 PostgreSQL 接口预留**：基于 `System.Data.Common.DbConnection` 定义 `IPostgreSqlPluginStorage` 与 `IPostgreSqlStorageHelper`，既提前锁定多后端边界，又保持 MVP 单包 `LazyTuiHub.Sdk` 轻盈干净。
- **纯本地存储与多节点 Workflow 分责**：工作区存储严格驻留在主工作区宿主本地；跨节点 IO 与归属绑定调度仍归属 Workflow 层（[框架](2026-11-17-mvp-framework.zh.md) · [多节点协调](2026-11-19-mvp-coordination.zh.md)）。

## 开放项与目标范围

按后端区分的存储契约（`IPluginStorage`、`ISqlitePluginStorage`、`IPostgreSqlPluginStorage`、`IPostgreSqlStorageHelper`）、插件作用域 `IPluginAccess`、可选 `LazyTuiHub.Sdk.Sqlite` 工具箱与宿主私有 `LazyTuiHub.Dao` 分布在 [SDK 存储契约](../../src/LazyTuiHub.Sdk/Storage/)、[SDK SQLite 工具](../../src/LazyTuiHub.Sdk/Sqlite/)、[LazyTuiHub.Dao](../../src/LazyTuiHub.Dao/) 与 [Framework storage](../../src/LazyTuiHub.Framework/Storage/)；`Rss`、`Articles`、`Calendar`、`Gallery`、`Audio`、`Games` 与 `DailyJournal` 均已迁移至独立插件 SQLite 库。PostgreSQL 运行时实现作为未来扩展保留在预留接口之后。
