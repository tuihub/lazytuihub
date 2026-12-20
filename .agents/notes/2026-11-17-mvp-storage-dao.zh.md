---
status: proposed
category: architecture
---
# MVP 存储、DAO 访问与数据迁移

[English](2026-11-17-mvp-storage-dao.en.md) | 中文

## 有效契约与边界

本 Note 定义单库 SQLite 基线、可读命名空间约定、框架内置 DAO 原语、显式数据保留与按归属独立分轨的数据迁移契约，衔接[框架](2026-11-17-mvp-framework.zh.md)、[可信插件](2026-11-17-mvp-plugins.zh.md)、[账户与访问控制](2026-11-19-mvp-account-identity.zh.md)、[多节点协调](2026-11-19-mvp-coordination.zh.md)与[三层配置合并与便携分发](2026-12-19-configuration-and-portable-delivery.zh.md)。

- **单库 SQLite 基线（`workspace.db`）**：工作区位置通过统一目录配置项 `workspace` 经三层配置合并提供（`命令行 > 必需的 config.toml > 编译期便携注入`，[配置与交付约定](2026-12-19-configuration-and-portable-delivery.zh.md)），并在 `<workspace>/` 下统一存放 `workspace.db`、`keys/`、`plugins/`、`plugin-data/` 与 `catalogs/`。框架直接管理指向单一 `workspace.db` 的 `Microsoft.Data.Sqlite` 连接池（`Pooling = true`、`PRAGMA journal_mode = WAL`、`PRAGMA synchronous = NORMAL`、`PRAGMA busy_timeout = 5000`、`PRAGMA foreign_keys = OFF`，并在进程退出及维护钩子时显式调用 `SqliteConnection.ClearPool` 释放句柄）。
- **退场多后端 DAO 中介层**：SQLite 是宿主唯一一等工作区存储引擎。目标契约移除三模式多后端注册表（`DaoRegistry`、`DaoMode`、`DaoCapability`、`DaoRequirement`）、独立的 `Storage.Sqlite` 包装插件、UTF-8 十六进制表名编码（`DaoNames`）以及无业务消费的全局 `DataCatalog`（`data_objects` / `data_relations` 同事务强绑定）。插件若需连接工作区以外的外部数据源（如只读上游 `.sqlite` 目录库），由插件自行管理驱动。
- **全信任模型下的所有权约定**：在单进程全信任插件模型（[可信插件](2026-11-17-mvp-plugins.zh.md)）下，插件不触碰框架保留表 `_sys_*` 或其他插件表属于架构所有权约定而非安全沙箱；通过独立公开的 SDK 表面积表达边界（[LazyTuiHub.Sdk](../../src/LazyTuiHub.Sdk/Storage/) 定义 `IPluginStorage`、`IPluginDb`、`IUserKvStore`、`IPluginKvStore`、`ISqliteFtsIndex` 及迁移／DAO 值类型，而 `workspace.db`、`SqliteDatabase` 与 `SchemaMigrator` 归宿主内部持有，`PluginRegistration` 仅暴露插件自身作用域存储接口与 `PluginDataDirectory`），不引入代理 `DbConnection` 包装或 SQL 语法拦截。

### 多用户共享表、可读命名与禁用物理外键

- **可读确定性前缀**：框架元数据保留 `_sys_*`（`_sys_migrations`、`_sys_kv`、`_sys_retention`、`_sys_receipts`、`_sys_plugin_catalog`、`_sys_access_users`、`_sys_access_devices`、`_sys_access_sessions`、`_sys_access_grants`）。插件领域表、视图与索引使用经白名单校验的可读 ASCII 前缀 `p_<publisher>_<name>__<table>`（逻辑名强制校验 `^[a-z][a-z0-9_]{0,63}$`；所有运行时值与 FTS5 查询均保持参数化）。
- **多账户共享表**：同一插件的所有账户共享 `workspace.db` 内的同一套物理表，不按账户拆分为独立 `.db` 文件，避免 `O(用户数 * 插件数)` 的小文件膨胀，同时保证跨账户授权共享（`UriGrant`）、公共上游抓取去重与全局后台调度保持单条 SQL 简洁可控。
- **聚合根归属与禁用物理 `FOREIGN KEY` 约束**：
  - 显式禁用 SQL 物理外键（`PRAGMA foreign_keys = OFF`）。
  - 放弃物理外键可杜绝单库中跨插件或插件对宿主表的结构耦合，避开 SQLite 中 `INSERT OR REPLACE`（底层 `DELETE` + `INSERT`）触发级联清空子表的陷阱，与不支持外键的 FTS5 虚表保持一致，并**解锁 SQLite 在 `BEGIN IMMEDIATE ... COMMIT` 事务内执行 100% 原子 DDL（含重建表）的能力**。
  - 聚合根表使用全局唯一主键（`id`）加 `account_id` 索引；子表通过单列逻辑父 ID（`calendar_id`、`game_id`）关联并在 Store 写事务内显式维护一致性，不再把多列 `(account_id, ...)` 复合键层层透传至每张子表。

### 框架内置存储原语与显式数据保留

| 原语 | 契约与职责边界 |
| --- | --- |
| 作用域 KV（`IUserKvStore` / `IPluginKvStore`） | 由 `_sys_kv(plugin_id, account_id, collection, key, value_json, updated_at, expires_at)` 承载。`UserKv` 自动从上下文 `IResourceAccess` 绑定 `account_id` 并校验集合 URI 权限（消除手拼 `account + "/"` 前缀与全表反序列化）；`PluginKv` 以 `account_id = ""` 存插件全局状态。支持单键 `Get` / `Put` / `Keep` / `Delete`、前缀分页列举与毫秒级 `expires_at`（`null` 表示永久）。 |
| 作用域关系与 FTS5（`IPluginDb` / `ISqliteFtsIndex`） | 打开连接池前自动核验集合 `IResourceAccess`（`Read` / `Write`），提供 `CurrentAccount`（及经授权跨账户共享／后台调度用的显式跨账户作用域开关）、轻量参数／行映射辅助方法、可选事务级幂等收据（`_sys_receipts`）与 FTS5 索引／检索辅助。 |
| 显式数据保留与宿主级卸载清理 | 业务表绝不隐式过期；仅显式注册的保留目标由宿主内置定时清理器清理（归属插件停用或缺失时照常清理，支持持久化 `dao pause` / `dao resume` 与逐目标诊断）。借助确定性 `p_<publisher>_<name>__*` 前缀与无物理外键约束，即使插件 DLL 已被删除，宿主也能在单事务内原子清空其表、`_sys_kv` 与 `_sys_migrations`。 |

### 按归属独立分轨的数据迁移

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

- **按 `owner_id` 独立建轨**：`owner_id` 在 `workspace.db` 中为 `"host"` 与每个 `<pluginId>` 维护互不干扰的迁移账本。不限长度的可排序字符串 `migration_id`（如 `"20261213_01_init"`）避免了 4 字节 `PRAGMA user_version` 上限及跨分支撞号问题，每次按 `migration_id` 字典序执行 `已注册 \ 已应用` 差集。
- **SQL、代码清洗与可重复定义并存**：版本化不可变迁移支持纯 `Sql`（校验 SHA-256 `checksum`）与 `Code`（`Action<SqliteConnection, SqliteTransaction>` 用于历史数据清洗与字段重算）；Flyway 风格的 `Repeatable` 定义（如 `observations` 视图或 FTS 触发器）按 `(owner_id, repeatable_id)` 跟踪，哈希变化时自动重建。
- **冷启动顺序、升级热备与单插件故障隔离**：冷启动先迁移 `"host"`，再按 `requires` 拓扑序逐个迁移激活插件，全部完成后才启动任务、工作流与端点；长期停用的插件重新启用时自动补齐跳过的迁移。只要本次启动检测到任意轨道有待执行迁移，宿主先用 SQLite `BackupDatabase` 生成一份在线快照（`workspace.pre-migrate.db.bak`）。每步迁移运行于 `BEGIN IMMEDIATE ... COMMIT` 事务内；若发生执行报错、校验和不匹配或出现旧版 DLL 无法识别的新 `migration_id`（降级保护），SQLite 仅回滚**该插件自身事务**，`PluginRuntime` 仅将**该插件**隔离为 `failed` 或 `blocked`，宿主与其他插件正常启动。

## 关键设计取舍

- **纯本地 DAO 与多节点 Workflow 分责**：DAO 严格限定为工作区宿主进程内本地 SQLite 访问，不做跨网 SQL/RPC 代理；多节点设备 IO、远端网络抓取以及 DAO 节点自动就地调度完全归属 Workflow 执行层（[框架](2026-11-17-mvp-framework.zh.md) · [多节点协调](2026-11-19-mvp-coordination.zh.md)）。
- **单库无物理外键优先于按用户分库或强外键**：保持工作区备份单文件原子性（`BackupDatabase` / `VACUUM INTO`）、杜绝小文件膨胀、保留跨用户单查询能力，并确保单库内插件独立升级时 DDL 可完整回滚。
- **薄内置原语优先于重型 ORM 或多后端中介**：去除无人消费的抽象层与代码生成迁移快照，同时消化掉重复的 `account_id`、`DataReader` 与过期清理样板代码。

## 开放项与目标范围

单库 SQLite 基线、统一的 `_sys_*` 宿主表（`_sys_migrations`、`_sys_kv`、`_sys_receipts`、`_sys_retention`、`_sys_plugin_catalog`、`_sys_access_*`）、移除的 `pipelines` 表持久化以及作用域化的 `IPluginStorage` 契约与实现分布在 [SDK 存储契约](../../src/LazyTuiHub.Sdk/Storage/)、[LazyTuiHub.Dao](../../src/LazyTuiHub.Dao/) 与 [Framework storage](../../src/LazyTuiHub.Framework/Storage/)，`Rss`、`Articles`、`Calendar` 与 `Games` 均已切换至可读表前缀与独立迁移轨。
