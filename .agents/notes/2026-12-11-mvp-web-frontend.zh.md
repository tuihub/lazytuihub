---
status: proposed
category: architecture
---
# MVP 内嵌纯 Web 前端与插件 UI 架构

[English](2026-12-11-mvp-web-frontend.en.md) | 中文

## 稳定性目标与平台基线

本决策用现有 .NET 宿主直接提供的内嵌纯 Web 前端取代已撤回的 [Avalonia Universal UI 方案](2026-12-08-mvp-avalonia-universal-ui.zh.md)。架构面向五年低维护周期：不再自研跨平台控件库，消除控件换肤补偿与人工像素对比维护税，将布局、文本排版、中日韩输入法、滚动、剪贴板与无障碍能力交由成熟浏览器引擎承担。

LazyTuiHub 遵循 [.NET 交付约定](2026-12-12-dotnet-delivery.zh.md)，锁定自包含 `.NET 10` JIT 运行时，仅在安全或平台必要时升级。Windows 7 SP1 x64（安装 [CLI 与 Windows 7 兼容性](2026-11-23-mvp-win7-cli.zh.md)记录的前置依赖后）仍是无头工作节点与 CLI 的最低兼容基线：`--worker=true` 直接运行完全相同的 C# 宿主与插件 `.dll`，无需另行维护独立 Agent；Windows XP 明确不在支持范围。集中式 UI 控制运行在现代常青桌面／移动浏览器或轻量 WebView 中，旧系统工作节点不承担本地图形渲染。

## 纯 Web 协议与统一宿主

Web 前端严格通过标准 HTTP/JSON 与 Server-Sent Events（SSE）通信，不引入任何私有 WebView JS 桥接：

| 界面通道 | 路径模式 | 职责 |
| --- | --- | --- |
| Proto JSON 转码 | `/v1/*` | 既有业务接口（`SessionService`、`RssService`、`ArticleService` 等），与远程 CLI 及生成客户端共用。 |
| 宿主 Web 控制面 | `/api/web/*` | 状态探测（`/api/web/status`）、鉴权后初始化（`/api/web/bootstrap`，返回 `accessEnabled`、`session`、`activePluginIds`、`pages` 与 `cluster`）、实时事件流（`/api/web/events`）、集群节点（`/api/web/nodes`）、工作流（`/api/web/workflows`）、插件管理（`/api/web/plugins`）、DAO 保留策略（`/api/web/dao`）、能力目录调用（`/api/web/capabilities`）及受控目录浏览（`/api/web/fs`，依据系统操作写权限或插件声明的 `PluginRegistration.FilesystemBrowsePermissions` 授权）。 |
| 插件 Web 端点 | `/api/plugins/<pluginId>/*` | 插件经 `PluginRegistration.MapEndpoints` 映射的自有 HTTP 路由，例如 `/api/plugins/lazytuihub.plugin.tuihub.games/*`。 |
| 静态外壳与插件资产 | `/`、`/assets/*`、`/plugins/<pluginId>/ui/*` | 由 [LazyTuiHub.Web](../../src/LazyTuiHub.Web/) 提供内嵌宿主 SPA 资产、SPA GET 回退及已激活插件的 JS／CSS 产物。 |

这套协议边界在同一 Kestrel 宿主下统一了本地模式（`mise run run`，默认监听 `http://127.0.0.1:5170`）与远程 HTTPS 模式。同一套界面可在任意标准浏览器或薄 WebView 容器中无差异运行。工作节点模式（`--worker=true`）永不映射 Web 外壳或 `/api/web/*`。

当 `Access:Enabled=true` 时，[AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs) 继续对所有数据与控制端点强制 HTTPS（明文 HTTP 返回 `403`）和 `Authorization: Bearer <token>`（支持可选 `X-LazyTuiHub-Account` 头，并附加 `Cache-Control: no-store`）。未登录的 `GET`/`HEAD` 仅放行静态宿主外壳资源、SPA 路由回退、已激活插件静态代码包（`/plugins/{pluginId}/ui/*`）和 `/api/web/status`（配合 `POST /v1/sessions:authenticateUser` 完成登录）。静态包仅含前端代码，不含工作区业务数据。

## 单 DLL 交付与版本节奏

宿主 Web 外壳（`src/LazyTuiHub.Web/web/dist/**/*`）作为 `EmbeddedResource` 嵌入 `LazyTuiHub.Web.dll` 的 `LazyTuiHub.WebShell/*` 命名空间；带界面的插件经 [LazyTuiHub.Sdk.targets](../../src/LazyTuiHub.Sdk/build/LazyTuiHub.Sdk.targets) 将各自 `web/dist/**/*` 嵌入单个插件 `.dll` 的 `LazyTuiHub.WebUi/*`，同时在嵌入的 `plugin.json` 中写入 `webEntry`。向用户交付时无需独立前端目录或运行期 Node.js 进程。

`LazyTuiHub.Web` 通过 `WebAssetStore` 统一读取内嵌宿主与插件资产，仅在 `PluginRuntime.IsActive(pluginId)` 为真时提供 `/plugins/{pluginId}/ui/*`（停用或缺失插件一律返回 `404`），并输出基于 SHA-256 的强 `ETag` 与 `304 Not Modified` 缓存协商。前端开发期间可通过 `LAZYTUIHUB_WEB_DEV_ROOT` 直接从磁盘读取宿主静态文件，无需重编 C#。构建、检查与发布规则见 [Web UI 工具链 Note](2026-12-12-web-ui-tooling.zh.md)，开发流程见 [Web 工作区指南](../../docs/development/web-workspace.zh.md)。

宿主与插件产物各自独立编译打包，因此宿主外壳与原生挂载契约可保持类似游戏引擎的保守大版本节奏，而官方插件可在小版本内快速演进，无需强绑定宿主同步升级。

## 原生 DOM 插件契约与官方前端栈

宿主与插件 UI 之间采用框架无关的原生 DOM 挂载契约，由仅含类型的 [plugin-contract.d.ts](../../.agents/web/plugin-contract.d.ts)（`@lazytuihub/plugin-contract`）定义：插件 ESM 入口导出 `mount(container: HTMLElement, context: PluginMountContext)`，返回 `PluginMountHandle`（`{ unmount(), update?(context) }`）或清理函数。`PluginMountContext` 仅暴露一套单一自洽接口——上下文信息（`pluginId`、`pageId`、`locale`、`reducedMotion`、`accessEnabled`、`session`、`activePluginIds`）、`signal`、`theme`（`SubscribableValue<ColorScheme>`）、`storage`、`navigation`、`shortcuts`、`events`、`api`（`fetch`、`fetchJson`）、`notify`、`browseDirectory` 与 `setPageBadge`——并在更新期间保持稳定的 `context` 对象引用。每个插件编译为完全自包含的 ESM 包（`dist/index.js` + `dist/style.css`），宿主与插件边界不共享 React、Zustand 或查询客户端运行时；未来插件可自由选择任意 Web 框架或原生 DOM，不受宿主前端框架约束。

官方内置 Web 界面（宿主外壳、Reader、Games）统一采用：

- **React 19** 与 `babel-plugin-react-compiler`，提供声明式 UI 与编译期自动记忆化。
- **Adobe Spectrum 2（`@react-spectrum/s2`）**，提供桌面级无障碍组件、明暗主题与编译期原子样式宏（`unplugin-parcel-macros` + `lightningcss`）。所有引入的代码均采用 Apache-2.0 许可；构建时由 `stripAdobeFontsPlugin()` 剥离内置 Adobe Clean 加载器与 `@font-face` 规则，确保不打包专有 Adobe Clean 字体、运行期不请求 `use.typekit.net`，统一采用系统与开源界面／等宽字体栈。
- **`@xyflow/react`**，用于宿主外壳中的 ComfyUI 风格交互式工作流节点画布。
- **`@tanstack/react-query`**，用于服务端状态缓存、游标分页与过期请求取消。
- **`zustand`**，用于简洁的模块级 UI 状态管理。

## 结构化防冲突隔离

依据[插件边界契约](2026-11-17-mvp-plugins.zh.md)，插件仍属于进程内完全受信任的扩展，而非不可信安全沙箱。C# 与 Web 双层通过结构化防冲突机制避免插件意外覆盖彼此的状态、路由、存储或快捷键：

| 层级 | 防冲突机制 |
| --- | --- |
| C# 存储与文件 | `DaoNames` 按插件 ID 为 SQL 表加命名空间；`PluginRegistration.PluginDataDirectory` 将插件私有文件隔离在 `<workspace>/plugins/<pluginId>`；受控权限资源使用 `lazytuihub://<pluginId>/...` URI。 |
| C# DI 与 HTTP | `PluginRuntime.ConfigurePlugin` 拒绝未带键的 `HttpClient` 与 `HttpMessageHandler` 注册（要求使用服务键，同时保留多实现插件接口）；插件通过 `PluginRegistration.FilesystemBrowsePermissions` 声明目录浏览权限，使 `LazyTuiHub.Web` 不硬编码任何插件 ID；插件路由命名空间限定于 `/api/plugins/<pluginId>/*`；静态 UI 资产仅在插件激活时经 `WebAssetStore` 从 `/plugins/<pluginId>/ui/*` 提供；`IWebEventBroadcaster` 为每条 SSE 事件封装 `pluginId`。 |
| Web 运行时与状态 | 每个插件运行在独立自包含的 ESM 闭包中，每次 `mount()` 创建全新的 `QueryClient` 与会话级 Zustand store，并在 `unmount()` 时完整释放。 |
| Web 存储、路由与生命周期 | `context.storage` 自动添加 `lth:${clusterId}:${pluginId}:` 前缀，插件不直接操作原始 `localStorage`；`context.navigation` 将子路由严格限定在 `/p/{pluginId}/{pageId}` 下；`context.signal`（`AbortSignal`）在卸载、切页或退出登录时自动中止在途 `context.api` 请求。 |
| Web 快捷键、事件与主题 | `context.shortcuts` 仅在该插件位于前台时派发，且自动避让可编辑输入框、IME 组合态与已打开的宿主弹窗；`context.events` 按 `event.pluginId === pluginId` 严格过滤宿主 SSE 流；各插件在容器内挂载独立 Spectrum `<Provider elementType="div">`，从 `context.theme` 同步明暗主题，并将自定义 CSS 变量限定在自身根选择器而非 `:root`。 |

## 已实现范围与验证边界

- **宿主 Web 外壳（`src/LazyTuiHub.Web/web`）**：实现鉴权登录门控（`/api/web/status`、`POST /v1/sessions:authenticateUser`、`POST /v1/sessions:revokeSession` 及账户头切换）、可折叠工作站侧栏（动态加载 `DeclaredPage` 模块与 `setPageBadge` 实时计数）、节点与集群控制面（`/nodes`）、`@xyflow/react` 交互式工作流画布（`/workflows`，支持从已注册节点描述符添加节点、DAG 自动布局、节点参数编辑、缺失插件诊断、保存与执行）、基于 `/api/web/capabilities` 的全局 `Cmd/Ctrl+K` 操作面板与 `/operations` 页面、受控宿主目录选择弹窗（经 `context.browseDirectory()` 访问 `/api/web/fs`），以及统一设置（`/settings`，涵盖明暗／减弱动效外观、账户与 URI 授权、无损插件启停／配置／hook 与重启提示，以及存储与 DAO 保留策略）。
- **Reader 插件（`plugins/LazyTuiHub.Plugin.TuiHub.Articles/web`）**：调用 Articles Proto JSON 路由（`/v1/articles`、`:summarize`、`:markRead`、`:markUnread`），并在 `lazytuihub.plugin.tuihub.rss` 激活时接入 RSS 路由（`/v1/feeds`、`:refresh`、`:checkFeedAccess`）。提供随容器宽度自适应的三栏阅读台、不因选中自动标读且在未读视图标读后保持当前正文可读的显式已读语义，以及基于浏览器原生 `DOMParser` 的白名单 HTML 清洗器（直接挂载安全 DOM 节点，零 `dangerouslySetInnerHTML`，过滤脚本、样式、iframe、表单与危险协议）。
- **Games 插件（`plugins/LazyTuiHub.Plugin.TuiHub.Games/web`）**：调用 `/api/plugins/lazytuihub.plugin.tuihub.games/*`（含返回 `{ id, name, description }` 扫描器描述的 `/overview`，以及在单事务内接受 `{ title, categories, fields }` 的 `PATCH /games/{id}/fields`）。提供范围／来源侧栏与“来源与目录”主画布视图、2:3 封面海报网格（含同行对齐与缺图占位）及 Spectrum `TableView`、防过期异步覆写的可折叠右侧检查器（展示本地安装、在线持有与逐字段来源／一键恢复上游值），以及全部六个交互弹窗（新增游戏、连接账户含掩码令牌及 `202 pending` Steam OpenID 轮询、经 `context.browseDirectory()` 扫描本地目录、目录识别匹配、元数据编辑、观察记录迁移／拆分）。

自动化检查覆盖 TypeScript 类型校验、Biome 检查与格式化、Vite 宿主与插件产物约束（零 `@font-face`／`typekit.net` 引用、插件 ESM 零未解析裸导入）以及后端 Web／Games 集成测试（`tests/LazyTuiHub.Tests/Web/`）。真实浏览器交互、中文输入法组合、读屏播报与跨浏览器渲染按 [UI 验证指南](../../docs/development/web-ui-review.zh.md)执行，构建通过本身不构成实机浏览器验收。
