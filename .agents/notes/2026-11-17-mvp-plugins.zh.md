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
| 核心必需插件 | 宿主仅将 `Core`（定时器、通用 HTTP 节点）标记为必需；工作区 SQLite DAO、独立迁移与保留清理由宿主与框架内置提供。其余内置插件均可停用；即使必需插件缺失，最小框架仍可启动并保留诊断与已存元数据。 |
| 发现与清单 | 内置目录（`{AppContext.BaseDirectory}/plugins`）与可选工作区目录（`<workspace>/plugins`）统一采用 `manifest.toml`（由 `Tomlyn` 解析，支持带引号 `["<id>"]` 与不带引号 `[<id>]` 表头、可选 `assembly` 与可选 `required`）。省略 `assembly` 时，宿主不扫描目录，按确定性大小写规则直接定位 `<root>/<id>/LazyTuiHub.Plugin.<PascalCase>.dll`（`lazytuihub.plugin.` -> `LazyTuiHub.Plugin.`，其余点分段按 `-` 切分并首字母大写；自定义大小写或文件名可通过 `assembly` 显式指定）。默认启动合并内置目录与可选工作区目录（同 ID 时工作区覆盖内置并输出启动警告同时保留 `Required`；`<workspace>/plugins` 或其清单不存在时静默跳过；工作区 `manifest.toml` 损坏时记录 `DiscoveryError` 而不阻断内置插件）。显式传入 `--plugin-directory <dir>` 时将其作为唯一插件目录。 |
| 源码与标识 | 每个插件 ID（`lazytuihub.plugin.<publisher>.<name>`，小写 ASCII／数字／连字符）在 [plugins](../../plugins/) 下拥有一个根项目及 `plugins/<id>/` 中的入口 DLL。默认项目、程序集和根命名空间采用完整点分 PascalCase ID，`PackageId` 可独立变化。每个宿主进程对同一 ID 最多装配一个实例。 |

### 入口点、SDK 与四象限集成

每个插件根项目引用 [LazyTuiHub.Sdk](../../src/LazyTuiHub.Sdk/)——独立的最底层契约程序集与 NuGet 包（`PackageId=LazyTuiHub.Sdk`，通过 `mise run pack:sdk` 打包、经 `mise run verify:sdk` 执行跨仓库端到端验证），拥有**零**内部 `ProjectReference`（仅依赖 `Microsoft.Data.Sqlite` 与 `Microsoft.AspNetCore.App`）。全部面向插件的契约——入口点、存储（`IPluginStorage`、`IPluginDb`、`IUserKvStore`、`IPluginKvStore`、`ISqliteFtsIndex`）、资源权限（`IResourceAccess`、`SpaceResourceAccess`、`ResourceUri`、`AccessMode`）、工作流与共享节点辅助（原 `LazyTuiHub.Nodes` 已并入 `Sdk`：`INodeRegistration`、`INodeContext`、`StreamNodes`、`PacketOperation`、`ExecutionResources`）以及交互能力（`[Capability]`、`InteractionOutput`）——均收口在统一的 `LazyTuiHub.Sdk` 命名空间下，外部插件仅需一条 `using LazyTuiHub.Sdk;` 即可完成编译。插件声明 `PluginId`、`Title`、可选 `PluginVersion` 及 `PluginEntryPoint`（`Server`、`Client`；入口类型可为带公开无参构造的 `internal` 类）。SDK 的 MSBuild 目标文件（同时打包至 `build/` 与 `buildTransitive/`）生成并嵌入 `LazyTuiHub.plugin.json`（含 `web/` 时写入 `webEntry`）与 `PluginProject.g.cs`、将 `web/dist/**/*` 嵌入 `LazyTuiHub.WebUi/*`，并写入分发索引 `plugins/manifest.toml`。

| 进程模式 | 加载的入口点 |
| --- | --- |
| Server / Web 宿主 | `Server`（同时为激活插件托管内嵌 `LazyTuiHub.WebUi/*`） |
| 工作节点（`--worker=true`） | `Server`（运行同一 DLL，不映射 Web UI） |
| 本地 CLI | `Server` 与 `Client` |
| 远程 CLI | `Client` |

- **`Server`（`IApplicationPlugin`）**：注册业务服务、工作流节点（`INodeRegistration`）、内存态代码声明工作流（`PluginRegistration.Workflows` 或 `StreamWorkflow.Chain`，每次启动实时注册）、数据结构迁移（`Migrations` / `RepeatableMigrations`）、显式 KV 保留清理目标（`Retentions`）、后台任务、可选 `cleanup`/`uninstall` 钩子、可选工作区搜索提供方（`PluginRegistration.Search`，将 `PluginSearchQuery` 映射为遵守空间与 URI ACL 隔离且携带规范 `ResourceUri` 的 `PluginSearchHit`，宿主绝不直接查询插件表）、单向资源深链声明（`PluginRegistration.ResourceLinks`，将 `lazytuihub://<space>/<pluginKey>/...` 映射至 SPA 页面子路由）、可选冷启动 AuthN／AuthZ SPI 提供方（`PluginRegistration.AuthProviders` / `PluginRegistration.PermissionProviders`，仅在激活态绑定并执行启动期 Fail-Closed 校验）、Web 页面、HTTP 端点与目录浏览权限。
- **`Client`**：注册跨界面共享的交互能力（`AddCapabilities<T>` / `[Capability]`），并为 CLI 绑定本地服务或远程 HTTP 客户端。
- **四象限 Web 与 API 集成**：
  - **插件前端（`/plugins/{pluginId}/*`）**：通过 `PluginRegistration.Pages` 声明页面（`DeclaredPage(Id, Title, Icon, RequiredReadResource, Order, LocalizedTitles)`）。页面 ID `"assets"` 为保留字，由 `PluginRuntime.ValidateContributions` 拒绝，因为 `/plugins/{pluginId}/assets/*` 专用于仅激活插件的内嵌静态资源（停用或缺失返回 `404`，绝不回退 SPA）。UI 产物导出原生 DOM `mount(container, context)`，不限制第三方前端框架。
  - **插件后端 API（`/api/plugins/{pluginId}/*`）**：通过 `PluginRegistration.MapEndpoints` 注册路由，`PluginEndpoints` 将缓冲的 `DataSources` 提交到 `parent.MapGroup("/api/plugins/{pluginId}")`。暴露 HTTP 接口的官方内置插件（`Rss`、`Articles`、`Calendar`、`Games`、`Gallery`、`Audio`）统一使用 Proto + Google AIP（`/api/plugins/{pluginId}/v1/*`）；**第三方插件在 `/api/plugins/{pluginId}/*` 下不限制 API 格式**（REST、RPC、Proto 或自定义 HTTP），并自动继承 `AccessHosting` 的 HTTPS／Bearer 鉴权与激活态 `404` 生命周期。
  - **防冲突与宿主权限**：`PluginRegistration.Storage`（`IPluginStorage`，提供 `IPluginDb` / `IUserKvStore` / `IPluginKvStore` 与 `ISqliteFtsIndex`）以可读前缀 `p_<publisher>_<name>__*` 隔离领域表、以 `pluginId` 隔离 `_sys_kv`；`PluginRegistration.PluginDataDirectory` 将插件文件隔离在 `<workspace>/plugin-data/<pluginId>`；`PluginRegistration.FilesystemBrowsePermissions` 声明宿主 `/api/v1/filesystem:browse` 授权而无需在 `LazyTuiHub.Web` 硬编码插件 ID；`PluginRuntime.ConfigurePlugin` 拒绝未带 Key 的 `HttpClient`／`HttpMessageHandler` DI 注册（要求使用 keyed service 同时保留多提供方接口）；`PluginRuntime.ValidateContributions` 强制约束 `Pages.RequiredReadResource`、`FilesystemBrowsePermissions` 与 `NodeDescriptor.DataAccess` 仅指向声明插件自身前缀；插件资源 URI 锚定在 `lazytuihub://<space>/<pluginKey>/...` 并经 `IResourceAccess` 核验（[账户与访问控制](2026-11-19-mvp-account-identity.zh.md)）。

### 插件关系与版本

在 `ProjectReference`、`PackageReference`、`PluginProjectReference`、`PluginReference` 或 `PluginAlias` 上声明 `PluginRelation`（`requires` / `compatibleWith`）与可选 NuGet SemVer `PluginVersionRange`（`NuGet.Versioning`，如 `[1.0.0,2.0.0)`）。多域 `compatibleWith` 扩展插件（如跨 Games／Gallery／Audio 的 `Steam`、`GOG` 与跨 Games／Audio 的 `Bangumi`）通过 `PluginRegistration.HasPeer(pluginId)` 配合 `[MethodImpl(MethodImplOptions.NoInlining)]` 隔离辅助方法按需装配各域绑定，确保任意宿主域插件停用时不会触发该域类型加载。优先以类型化工作流节点协作；直接引用公开类型（如引用 [Games 提供方契约](../../plugins/LazyTuiHub.Plugin.TuiHub.Games/Providers/)）由双方共担兼容性。

| A 对 B 的声明 | B 缺失或停用 | B 版本匹配 | B 超出范围或缺少版本 |
| --- | --- | --- | --- |
| `requires` | 阻断 A。 | 先配置 B；本地激活 A 要求 B 已激活。 | 阻断 A 并报告 B、要求范围与已装版本。 |
| `compatibleWith` | A 独立启动。 | 功能运行时可使用 B；启动顺序不限。 | 阻断 A；B 按自身声明运行。 |

版本范围约束本地装配；多节点执行要求所有工作节点安装的插件 ID 与版本与主节点完全一致（[多节点协调](2026-11-19-mvp-coordination.zh.md)）。

### 元数据归属与无损启停

- **框架独占元数据写入**：插件目录、节点／页面／命令／任务声明、迁移账本（`_sys_migrations`）与保留元数据（`_sys_retention`）仅由框架写入 `workspace.db`，激活的工作流则以代码声明态驻留内存。插件通过 `PluginRegistration.Storage` 写入各自的 `p_<publisher>_<name>__*` 领域表与 `_sys_kv`。声明以 JSON 持久化，不加载插件程序集即可读取，完整保留 `pluginId` 来源，不自动删记录或猜归属。
- **三态分离**：用户启停意图、程序集／依赖可用性与本次启动激活态（`active`、`disabled`、`blocked`、`maintenance`、`inactive`、`failed`）独立记录；DLL 缺失绝不改写已存启用意图。
- **分阶段冷启动**：迁移宿主轨道 -> 读取目录与意图 -> 发现程序集 -> 按 `requires` 拓扑收集 DI 服务 -> 若有待执行迁移则生成升级前热备 -> 按 `requires` 顺序激活插件（逐插件事务执行 `_sys_migrations`，失败或降级仅隔离该插件） -> 注册节点、端点与内存工作流 -> 校验任务可行性并启动。注册顺序绝不影响跨插件可行性。

| 操作 | 行为边界 |
| --- | --- |
| 停用／启动缺失 | 隐藏能力、路由、页面、工作流并使资产返回 `404`，停止任务；完整保留业务数据、迁移记录、元数据与配置。绝不调用 `cleanup` 或 `uninstall`。 |
| 重新启用／恢复 DLL | 自动补齐期间跳过的 `_sys_migrations`，按既有标识、配置和数据重新绑定，不重复创建默认任务或覆盖用户修改。 |
| 显式 `cleanup` / `uninstall` | 仅在用户确认后通过 `--command plugins` 或宿主设置（`ControlService.InvokePluginHook`）触发。已停用目标若声明自定义 C# `cleanup`/`uninstall` 钩子，需通过 CLI 冷启动维护模式执行（仅加载钩子，不激活节点、路由、命令或任务）。执行 `uninstall` 时，在运行可选插件钩子后，宿主可直接在 CLI 或 Web 设置中确定性地清除该插件的 `p_<publisher>_<name>__*` 表／视图、`_sys_kv`、`_sys_receipts`、`_sys_retention` 与 `_sys_migrations`（即使已停用或插件 DLL 已缺失）。`uninstall` 暂不删 DLL 或目录行。 |
| 显式保留清理 | 显式 `PluginRegistration.Retentions` 独立于启停授权 `_sys_kv` 集合定时过期；归属插件停用或缺失时，宿主内置清理器仍继续清理。 |

## 关键设计取舍

- **无损保留而非 Factorio 式剔除**：缺失声明绝不清除已存数据或配置；不同于 Factorio 模组，插件不能直接修改全局框架原型声明。
- **同进程可信契约**：禁止插件直接写框架 `_sys_*` 元数据属于接口与存储分层约定，而非进程内安全沙箱。
- **不承诺局部激活全局回滚**：运行期通过 Host/DI 取消机制协作释放资源（与持久数据清理分离）；除每插件事务性 Schema 迁移外，插件初始化副作用无全局回滚保证。活动队列与节点状态驻留内存，不跨冷重启保留。

## 开放项与目标范围

已由多进程 CLI、Web、生命周期、存储、SDK 边界与仓库外 NuGet 打包（`mise run verify:sdk`）测试验证启停／缺失／恢复、维护模式钩子、事务回滚、单插件迁移故障隔离、仅激活态 `/plugins/{id}/assets/*` `404` 边界及保留页面名 `"assets"` 拒绝。后续开放项：初始化失败清理、私有原生依赖打包、持久运行状态保留、更丰富的钩子进度与结果，以及卸载删除代码文件。
