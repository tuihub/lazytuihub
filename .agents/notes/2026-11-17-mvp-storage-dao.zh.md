---
status: proposed
category: architecture
---
# MVP 存储、DAO 访问与数据保留

[English](2026-11-17-mvp-storage-dao.en.md) | 中文

## 有效契约与边界

本 Note 定义多后端 DAO 访问模式、插件命名空间、工作区事务与显式数据保留契约，衔接[框架](2026-11-17-mvp-framework.zh.md)、[可信插件](2026-11-17-mvp-plugins.zh.md)、[账户与访问控制](2026-11-19-mvp-account-identity.zh.md)与[.NET 工具链与发布交付](2026-12-12-dotnet-toolchain-delivery.zh.md)。

- **工作区路径与隔离**：本地构建与本地发布包必须显式提供 `--database` 或 `database` 配置；`keys/` 与插件默认目录跟随工作区，仅 CI 发布包可默认使用用户应用数据目录（[交付约定](2026-12-12-dotnet-toolchain-delivery.zh.md)）。
- **账户与插件归属**：插件 ID 划分物理表命名空间，表内记录在三种 DAO 模式下均按受信任的账户 ID 隔离（读、写、列表、FTS5 与关系查询均遵守账户边界）。插件拥有各自 Schema，MVP 不承诺历史原型表迁移或兼容。

### 三种 DAO 访问模式

| 模式 | 向消费者提供的契约 | 可移植性与声明边界 |
| --- | --- | --- |
| 跨后端一致封装（`Portable`） | 统一行为契约（如带可选 TTL 的 `IRecordDao` 键值 JSON 记录：`CreateTable`、`Put`、`Read`、`Keep`、`DeleteExpired`）。 | 消费者仅依赖公共契约；[LazyTuiHub.Dao](../../src/LazyTuiHub.Dao/) 不含任何 SQLite 驱动引用。 |
| 后端专用封装（`BackendSpecific`） | 保留底层类型与查询语义的专用接口（如 SQLite FTS5 分词与排序）。 | 消费者须声明具体专用契约；“全文搜索”这类泛标签不代表不同后端行为一致。 |
| 原生访问（`Native`） | 直接获取连接／客户端／句柄（`IConnectionSource`）执行原生 SQL、DDL 或索引。 | 消费者声明后端与实例需求并负责释放连接；框架仅管理绑定生命周期。 |

插件可混用三种模式。提供方发布 `DaoCapability(Mode, Contract, Instance, Backend)`，消费者在 `Configure` 阶段声明 `DaoRequirement` 并通过 `DaoScope.Get` 获取实例。绑定不依赖清单顺序（SQLite 在临时 FTS5 表探测成功后才广告 FTS5）。具体表目标 `DaoTable(namespace, name)` 在调用时传入，无需预先注册业务表。

### 命名空间、事务与数据保留

- **标识符安全**：`DaoNames` 将命名空间与表名分别进行 UTF-8 十六进制编码并拼接固定前缀与分隔符，保留 Unicode 与大小写区分，使动态 SQL 标识符仅含安全十六进制字符；值与搜索词保持参数化（[SQLite 命名解析](https://www.sqlite.org/lang_naming.html)）。
- **工作区原子事务**：[SqliteDatabase](../../src/LazyTuiHub.Framework/Storage/SqliteDatabase.cs) 在 `Storage.Sqlite` 缺失时仍维持最小框架元数据与诊断。[BusinessStorage](../../src/LazyTuiHub.Framework/Storage/BusinessStorage.cs) 在共用 `workspace` `IConnectionSource` 时将业务写入与框架关系注册纳入同一事务（例如 [ArticleStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Articles/Backend/ArticleStore.cs) 原子提交文章、FTS5 索引与来源关系；[RssStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssStore.cs) 与 [RssDetails](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssDetails.cs) 共用同一工作区）。SQLite WAL 配合 `ATTACH` 不保证跨库崩溃原子性（[SQLite WAL](https://www.sqlite.org/wal.html)）。
- **仅显式授权保留清理**：

| 数据角色 | 归属与保留边界 |
| --- | --- |
| 框架元数据 | 由框架独占写入；即使存储提供方或业务插件缺失仍可读。 |
| 业务数据 | 由插件拥有；跨启停／缺失无损保留，绝不根据表名推断 TTL。 |
| 委托过期记录 | 仅由显式 `PluginRegistration.Retentions` 授权。共享清理器（`Storage.Sqlite`，启动时及每 `cleanupInterval` 默认 1 分钟运行）只访问已委托目标，按目标记录上次尝试／删除条数／错误，单目标失败不阻断其余目标。 |
| 运行状态与快照 | 活动队列与同步组驻留内存；持久化执行输入与不可变内容快照与记录 TTL 职责分离。 |

- **记录过期语义**：记录保存毫秒精度绝对 `expiresAt`（`null` 表示永久；RSS `detailRetention` 默认不设过期，抓取记录不含正文）。`Put` 写值与过期时间；`Read` 按键排序、不续期且默认隐藏 `expiresAt <= now` 的行（诊断模式可显式读取）；`Keep` 清除未删行的过期时间；`DeleteExpired` 单语句删除（文件收缩 `VACUUM` 独立处理）。`dao pause` / `dao resume`（CLI `--command dao` 或宿主设置 `ControlService`）跨重启保留。归属插件停用或缺失时只要存储提供方激活仍继续清理；提供方缺失则保留数据与策略并报 `unavailable`。

## 关键设计取舍

- **领域表优先于万能 KV**：复杂业务保留独立表、约束和 FTS5 索引，不强行压平为通用 KV 文档模型；仅在键值 JSON + TTL 契合时使用 `IRecordDao`。
- **数据归属与存储提供方分离**：选用模板或委托清理不转移业务归属，定时保留任务绝不替代显式 `cleanup`/`uninstall` 维护钩子。
- **单机 SQLite 与多节点边界**：各实例访问本地存储，跨机访问走服务连接而非共享 SQLite WAL（[多节点协调](2026-11-19-mvp-coordination.zh.md)）。备份与恢复须将数据库、`keys/`、内容与配置视作完整工作区。
- **不预建通用 ORM 或原型迁移框架**：ADO.NET 保持公共契约无驱动耦合，允许后端专用 SQL；MVP 不为临时表结构预先建设通用迁移系统。

## 开放项与目标范围

已在 [LazyTuiHub.Dao](../../src/LazyTuiHub.Dao/) 与 [Storage.Sqlite](../../plugins/LazyTuiHub.Plugin.TuiHub.Storage.Sqlite/) 实现，测试覆盖三种模式、十六进制标识符安全、过期可见性、`Keep`、暂停持久化、归属停用时的委托清理、提供方 DLL 缺失／恢复，以及 FTS／业务／目录联合回滚。按优先级排列的开放项：（1）按节点／多实例／远程 DAO 绑定；（2）查询／分页／索引辅助工具及第二后端可移植性验证；（3）执行输入挂起、崩溃释放、永久撤回委托及分批清理预算；（4）跨存储权威提交协议；（5）不可变内容快照与位置标识；（6）工作区一致备份恢复与持久化运行状态。
