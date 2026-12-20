---
status: proposed
category: architecture
---
# MVP 可信插件与无损启停

[English](2026-11-17-mvp-plugins.en.md) | 中文

## 有效契约与边界

本 Note 定义可信插件的冷启动装配、清单归属、四象限 Web／API 集成以及无损启停契约，衔接[框架](2026-11-17-mvp-framework.zh.md)、[节点执行](2026-11-17-mvp-node-execution.zh.md)、[存储与 DAO](2026-11-17-mvp-storage-dao.zh.md)、[API 传输与路由](2026-12-19-api-transport-and-routing.zh.md)与[Web 前端](2026-12-11-mvp-web-frontend.zh.md)。

### 执行模型与打包约定

| 边界 | 约定 |
| --- | --- |
| 执行与信任 | 宿主与插件同进程运行，直接通过 C# 调用并共用默认 `AssemblyLoadContext`（私托管依赖经 `AssemblyDependencyResolver` 解析）。插件完全受信任，不提供进程内沙箱、运行期卸载或热重载。 |
| 生命周期 | 仅在冷启动时加载。启停状态、设置与程序集替换均在下次重启生效。 |
| 核心必需插件 | 宿主仅将 `Core`（定时器、通用 HTTP 节点）标记为必需；其余内置插件均可停用；即使必需插件缺失，最小框架仍可启动并保留诊断与已存元数据。 |
| 发现与清单 | 内置目录（`{AppContext.BaseDirectory}/plugins`）与可选工作区目录（`<workspace>/plugins`）统一采用 `manifest.toml`（由 `Tomlyn` 解析，支持带引号 `["<id>"]` 与不带引号 `[<id>]` 表头、可选 `assembly` 与可选 `required`）。省略 `assembly` 时，宿主不扫描目录，按确定性大小写规则直接定位 `<root>/<id>/LazyTuiHub.Plugin.<PascalCase>.dll`（`lazytuihub.plugin.` -> `LazyTuiHub.Plugin.`，其余点分段按 `-` 切分并首字母大写；自定义大小写或文件名可通过 `assembly` 显式指定）。默认启动合并内置目录与可选工作区目录（同 ID 时工作区覆盖内置并输出启动警告同时保留 `Required`；`<workspace>/plugins` 或其清单不存在时静默跳过；工作区 `manifest.toml` 损坏时记录 `DiscoveryError` 而不阻断内置插件）。显式传入 `--plugin-directory <dir>` 时将其作为唯一插件目录。 |
| 源码与标识 | 每个插件 ID（`lazytuihub.plugin.<publisher>.<name>`，小写 ASCII／数字／连字符）在 [plugins](../../plugins/) 下拥有一个根项目及 `plugins/<id>/` 中的入口 DLL。默认项目、程序集和根命名空间采用完整点分 PascalCase ID，`PackageId` 可独立变化。每个宿主进程对同一 ID 最多装配一个实例。 |

### 入口点、SDK 与四象限集成

每个插件根项目引用 [LazyTuiHub.Sdk](../../src/LazyTuiHub.Sdk/)——独立的最底层契约程序集与单一 NuGet 包（`PackageId=LazyTuiHub.Sdk`，通过 `mise run pack:sdk` 打包、经 `mise run verify:sdk` 执行跨仓库端到端验证），拥有**零**内部 `ProjectReference`（仅依赖 `Microsoft.Data.Sqlite` 与 `Microsoft.AspNetCore.App`）。核心面向插件契约——入口点、按后端区分的存储契约（`IPluginStorage`、`ISqlitePluginStorage`、接口预留的 `IPostgreSqlPluginStorage` / `IPostgreSqlStorageHelper`）、插件作用域资源权限（`IPluginAccess`、`IResourceAccess`、`SpaceResourceAccess`、`ResourceUri`、`AccessMode`）、工作流与共享节点辅助（`INodeRegistration`、`INodeContext`、`StreamNodes`、`PacketOperation`、`ExecutionResources`）以及交互能力（`[Capability]`、`InteractionOutput`）——收口在 `LazyTuiHub.Sdk` 命名空间，而可选的 SQLite 工具函数（`PluginSqliteDatabase`、`SqliteSchemaMigrator`、`SqliteKvStore`、`SqliteFtsIndex`、`AddSqliteDatabase`）位于同一 NuGet 包内的 `LazyTuiHub.Sdk.Sqlite` 命名空间。插件声明 `PluginId`、`Title`、可选 `PluginVersion` 及 `PluginEntryPoint`（`Server`、`Client`；入口类型可为带公开无参构造的 `internal` 类）。SDK 的 MSBuild 目标文件（同时打包至 `build/` 与 `buildTransitive/`）生成并嵌入 `LazyTuiHub.plugin.json`（含 `web/` 时写入 `webEntry`）与 `PluginProject.g.cs`、将 `web/dist/**/*` 嵌入 `LazyTuiHub.WebUi/*`，并写入分发索引 `plugins/manifest.toml`。

| 进程模式 | 加载的入口点 |
| --- | --- |
| Server / Web 宿主 | `Server`（同时为激活插件托管内嵌 `LazyTuiHub.WebUi/*`） |
| 工作节点（`--worker=true`） | `Server`（运行同一 DLL，不映射 Web UI） |
| 本地 CLI | `Server` 与 `Client` |
| 远程 CLI | `Client` |

- **`Server`（`IApplicationPlugin`）**：注册业务服务、工作流节点（`INodeRegistration`）、内存态代码声明工作流（`PluginRegistration.Workflows` 或 `StreamWorkflow.Chain`，每次启动实时注册）、后台任务、可选工作区搜索提供方（`PluginRegistration.Search`，将 `PluginSearchQuery` 映射为遵守空间与 URI ACL 隔离且携带规范 `ResourceUri` 的 `PluginSearchHit`，宿主绝不直接查询插件存储）、单向资源深链声明（`PluginRegistration.ResourceLinks`，将 `lazytuihub://<space>/<pluginKey>/...` 映射至 SPA 页面子路由）、可选冷启动 AuthN／AuthZ SPI 提供方（`PluginRegistration.AuthProviders` / `PluginRegistration.PermissionProviders`，仅在激活态绑定并执行启动期 Fail-Closed 校验）、Web 页面、HTTP 端点与目录浏览权限。插件通过 `PluginRegistration.Storage` 与 `PluginRegistration.PluginDataDirectory` 自主管理持久化（宿主不再代管迁移、保留策略或 `cleanup`/`uninstall` 钩子）。
- **`Client`**：注册跨界面共享的交互能力（`AddCapabilities<T>` / `[Capability]`），并为 CLI 绑定本地服务或远程 HTTP 客户端。
- **四象限 Web 与 API 集成**：
  - **插件前端（`/plugins/{pluginId}/*`）**：通过 `PluginRegistration.Pages` 声明页面（`DeclaredPage(Id, Title, Icon, RequiredReadResource, Order, LocalizedTitles)`）。页面 ID `"assets"` 为保留字，由 `PluginRuntime.ValidateContributions` 拒绝，因为 `/plugins/{pluginId}/assets/*` 专用于仅激活插件的内嵌静态资源（停用或缺失返回 `404`，绝不回退 SPA）。UI 产物导出原生 DOM `mount(container, context)`，不限制第三方前端框架。
  - **插件后端 API（`/api/plugins/{pluginId}/*`）**：通过 `PluginRegistration.MapEndpoints` 注册路由，`PluginEndpoints` 将缓冲的 `DataSources` 提交到 `parent.MapGroup("/api/plugins/{pluginId}")`。暴露 HTTP 接口的官方内置插件（`Rss`、`Articles`、`Calendar`、`Games`、`Gallery`、`Audio`）统一使用 Proto + Google AIP（`/api/plugins/{pluginId}/v1/*`）；**第三方插件在 `/api/plugins/{pluginId}/*` 下不限制 API 格式**（REST、RPC、Proto 或自定义 HTTP），并自动继承 `AccessHosting` 的 HTTPS／Bearer 鉴权与激活态 `404` 生命周期。
  - **防冲突与宿主权限**：`PluginRegistration.Storage`（SQLite 部署下 `ISqlitePluginStorage` 指向 `<workspace>/plugin-data/<pluginId>`，未来 PostgreSQL 部署下 `IPostgreSqlPluginStorage` 指向独立 schema）与 `PluginRegistration.PluginDataDirectory` 将插件数据与宿主 `workspace.db` 及其他插件物理隔离；`PluginRegistration.Access`（`IPluginAccess`）统一封装空间与 URI ACL 校验；`PluginRegistration.FilesystemBrowsePermissions` 声明宿主 `/api/v1/filesystem:browse` 授权而无需在 `LazyTuiHub.Web` 硬编码插件 ID；`PluginRuntime.ConfigurePlugin` 拒绝未带 Key 的 `HttpClient`／`HttpMessageHandler` DI 注册（要求使用 keyed service 同时保留多提供方接口）；`PluginRuntime.ValidateContributions` 强制约束 `Pages.RequiredReadResource`、`FilesystemBrowsePermissions` 与 `NodeDescriptor.DataAccess` 仅指向声明插件自身前缀；插件资源 URI 锚定在 `lazytuihub://<space>/<pluginKey>/...` 并经 `IResourceAccess` 核验（[账户与访问控制](2026-11-19-mvp-account-identity.zh.md)）。

### 插件关系与版本

在 `ProjectReference`、`PackageReference`、`PluginProjectReference`、`PluginReference` 或 `PluginAlias` 上声明 `PluginRelation`（`requires` / `compatibleWith`）与可选 NuGet SemVer `PluginVersionRange`（`NuGet.Versioning`，如 `[1.0.0,2.0.0)`）。多域 `compatibleWith` 扩展插件（如跨 Games／Gallery／Audio 的 `Steam`、`GOG` 与跨 Games／Audio 的 `Bangumi`）通过 `PluginRegistration.HasPeer(pluginId)` 配合 `[MethodImpl(MethodImplOptions.NoInlining)]` 隔离辅助方法按需装配各域绑定，确保任意宿主域插件停用时不会触发该域类型加载。优先以类型化工作流节点协作；直接引用公开类型（如引用 [Games 提供方契约](../../plugins/LazyTuiHub.Plugin.TuiHub.Games/Providers/)）由双方共担兼容性。

| A 对 B 的声明 | B 缺失或停用 | B 版本匹配 | B 超出范围或缺少版本 |
| --- | --- | --- | --- |
| `requires` | 阻断 A。 | 先配置 B；本地激活 A 要求 B 已激活。 | 阻断 A 并报告 B、要求范围与已装版本。 |
| `compatibleWith` | A 独立启动。 | 功能运行时可使用 B；启动顺序不限。 | 阻断 A；B 按自身声明运行。 |

版本范围约束本地装配；多节点执行要求所有工作节点安装的插件 ID 与版本与主节点完全一致（[多节点协调](2026-11-19-mvp-coordination.zh.md)）。

### 元数据归属与无损启停

- **框架独占元数据写入**：框架独自维护 `workspace.db` 中的 `_sys_plugin_catalog`（已存规格、启停意图、配置与 JSON 声明）和宿主 `_sys_migrations`，激活的工作流则以代码声明态驻留内存。插件绝不访问 `workspace.db`，全部插件数据仅存放在自身隔离存储目标中（SQLite 下为 `<workspace>/plugin-data/<pluginId>`）。声明以 JSON 持久化，不加载插件程序集即可读取，完整保留 `pluginId` 来源，不自动删记录或猜归属。
- **三态分离**：用户启停意图、程序集／依赖可用性与本次启动激活态（`active`、`disabled`、`blocked`、`inactive`、`failed`）独立记录；DLL 缺失绝不改写已存启用意图。
- **分阶段冷启动**：迁移宿主 `workspace.db` -> 读取目录与意图 -> 发现程序集 -> 按 `requires` 拓扑配置启用／必需插件（插件在 `Configure` 阶段自行初始化／迁移私有存储，`SchemaCompatibilityException` 仅将其隔离为 `blocked`，其余异常隔离为 `failed`） -> 按 `requires` 顺序激活插件 -> 注册节点、端点与内存工作流 -> 校验任务可行性并启动。注册顺序绝不影响跨插件可行性。

| 操作 | 行为边界（底层零耦合） |
| --- | --- |
| 开关插件（`Enable` / `Disable`） | 仅修改 `_sys_plugin_catalog.enabled`（下次重启生效；`Required` 插件不可停用）。绝不触碰二进制、插件数据或其他元数据。 |
| 插件二进制与 `manifest.toml` | 视为用户／部署静态配置，宿主不自动删除或改写插件 DLL 与 `manifest.toml`。增删或恢复 DLL 不会改写启停意图、目录元数据或已存数据。 |
| 移除插件数据（`RemoveData`） | 仅清理插件隔离存储（SQLite 下删除 `<workspace>/plugin-data/<id>`；未来 PostgreSQL 下删除独立 schema），不要求插件处于启用／加载状态或二进制存在，也不触碰二进制与目录元数据。 |
| 移除插件元数据（`RemoveMetadata`） | 仅删除 `_sys_plugin_catalog` 中该插件记录，不触碰二进制或插件数据（若二进制仍在 `manifest.toml` 中，下次启动将按默认状态重新发现登记）。 |

## 关键设计取舍

- **无损保留而非 Factorio 式剔除**：缺失声明绝不清除已存数据或配置；不同于 Factorio 模组，插件不能直接修改全局框架原型声明。
- **同进程可信契约**：禁止插件直接写框架 `_sys_*` 元数据属于接口与存储分层约定，而非进程内安全沙箱。
- **不承诺局部激活全局回滚**：运行期通过 Host/DI 取消机制协作释放资源（与持久数据清理分离）；除每插件事务性 Schema 迁移外，插件初始化副作用无全局回滚保证。活动队列与节点状态驻留内存，不跨冷重启保留。

## 开放项与目标范围

已由多进程 CLI、Web、生命周期、存储、SDK 边界与仓库外 NuGet 打包（`mise run verify:sdk`）测试验证启停／缺失／恢复、正交数据与元数据移除、事务回滚、单插件迁移故障隔离、仅激活态 `/plugins/{id}/assets/*` `404` 边界及保留页面名 `"assets"` 拒绝。后续开放项：宿主设置页数据与元数据清理交互设计、私有原生依赖打包、持久运行状态保留以及 PostgreSQL 运行时实现。
