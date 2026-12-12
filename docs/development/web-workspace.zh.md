# Web 工作区前端（`LazyTuiHub.Web`）

[English](web-workspace.en.md) | 中文

LazyTuiHub 由 .NET 宿主（[LazyTuiHub.Web](../../src/LazyTuiHub.Web/)）直接提供内嵌纯 Web 前端。宿主 Web 外壳负责认证、节点／工作流控制面、操作检索、统一设置及原生 DOM 插件加载器；已激活且有权限的插件以嵌入 `.dll` 的独立自包含 ESM 包提供业务模块。架构决策见 [MVP Web 前端 Note](../../.agents/notes/2026-12-11-mvp-web-frontend.zh.md)与 [Web UI 工具链 Note](../../.agents/notes/2026-12-12-web-ui-tooling.zh.md)，验收范围见 [UI 验证指南](web-ui-review.zh.md)。

## 启动、构建与开发

```sh
mise run build:web
mise run build
mise run run
```

`mise run run` 使用 `.local/workspace/workspace.db` 启动 Kestrel 宿主，默认将 `ASPNETCORE_URLS` 设为 `http://127.0.0.1:5170`，在任意现代浏览器中打开即可访问。可在 `--` 后传入 `--database /path/to/workspace.db` 或 `--urls http://127.0.0.1:5080` 覆盖默认值。本地构建与本地 Release 包必须通过 `--database` 或 `database` 环境变量显式指定数据库，绝不暗自打开系统用户应用数据目录；只有 CI 发行包可使用平台每用户默认路径。[交付政策](../../.agents/notes/2026-12-12-dotnet-delivery.zh.md)

`mise run build:web` 构建宿主外壳（`src/LazyTuiHub.Web/web`）与全部插件 Web 产物（`plugins/*/web`）；`mise run check:web` 运行 Biome 检查与 `tsc --noEmit`；`mise run format:web`（或 `mise run format:code`）格式化前端与工具链文件。普通 `dotnet build` 在尚未构建 `web/dist/` 时仍可通过，便于纯 C# 快速迭代；`mise run build`、`check:analyzers` 与 `mise -E production run release` 会先执行 `build:web` 并启用 `-p:RequireWebAssets=true`；`mise run test` 也会在运行 xUnit 前先构建 Web 资产。

开发宿主外壳时，可启动 Vite 开发服务器代理到已运行的宿主（`LAZYTUIHUB_API_TARGET=http://127.0.0.1:5170` 代理 `/api`、`/v1` 与 `/plugins`），或在宿主进程设置 `LAZYTUIHUB_WEB_DEV_ROOT` 直接从磁盘加载前端构建输出而无需重编 C#。

```sh
mise exec -- pnpm --filter @lazytuihub/web-host exec vite --config ../../../.agents/web/vite.host.mjs
```

工作节点模式（`--worker=true`）直接运行完全相同的宿主和插件 `.dll`，且绝不映射 Web 外壳或 `/api/web/*`。

## 认证与统一本地／远程访问

本地与远程交互共用同一套 HTTP/JSON 与 SSE 协议，没有任何私有 WebView JS 桥接。本地单账户模式直接进入工作区；启用 `Access:Enabled=true` 后，[AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs) 对所有 `/v1/*`、`/lazytuihub.*` 与 `/api/*` 端点强制 HTTPS（明文 HTTP 返回 `403`）和 `Authorization: Bearer <token>`（支持可选 `X-LazyTuiHub-Account` 头，响应带 `Cache-Control: no-store`）。

未登录的 `GET`/`HEAD` 仅放行 `/api/web/status`、宿主静态资产（`/`、`/assets/*`、SPA 路由回退）及已激活插件静态包（`/plugins/{pluginId}/ui/*`，停用或缺失插件返回 `404`），配合 `POST /v1/sessions:authenticateUser` 完成登录。宿主外壳探测 `/api/web/status`，按需展示 Spectrum 2 登录页，通过 `X-LazyTuiHub-Account` 切换账户，并通过 `POST /v1/sessions:revokeSession` 退出登录。`WebAssetStore` 统一读取内嵌宿主与已激活插件静态包，并附带强 SHA-256 `ETag` 与 `304 Not Modified` 缓存协商。

## 宿主外壳与控制面

- **工作区侧栏**：从 `GET /api/web/bootstrap`（返回 `accessEnabled`、`session`、`activePluginIds`、`pages`、`cluster`）动态加载 **Modules**（按 `order` 排序的 `DeclaredPage`，受插件激活态与 `RequiredReadResource` 过滤），展示经 `context.setPageBadge(count)` 更新的实时角标；同时提供 **System** 入口、集群 ID、实时 SSE 连接状态（`/api/web/events`）与明暗主题快捷切换。
- **节点与集群（`/nodes`）**：调用 `GET /api/web/nodes`，展示主协调节点的资源与操作，以及各工作节点的在线／离线状态、广告资源、导出操作与故障诊断。
- **工作流（`/workflows`）**：按需加载基于 `@xyflow/react` 的交互式画布，对接 `GET/PUT /api/web/workflows` 与 `POST /api/web/workflows/{name}/execute`。支持从已注册描述符添加节点、连接／删除类型化端口、编辑节点 JSON 参数（`nodrag nowheel`）、DAG 自动布局、查看缺失插件或不可达节点诊断、保存定义及查看执行结果。
- **操作面板（`Cmd/Ctrl+K` 与 `/operations`）**：检索 `GET /api/web/capabilities`（源自与 CLI 共享的 `[Capability]` 方法），生成类型化参数表单（`text`、`number`、`boolean`、`enum`、`secret`）与 `dataLossNotice` 提示，并执行 `POST /api/web/capabilities/{group}/{action}`。
- **设置（`/settings`）**：分为 **Appearance**（即时明暗与减弱动效）、**Account & Grants**（会话信息、URI 授权表、账户切换与退出）、**Plugins**（`GET /api/web/plugins`，无损启停与重启提示、不透明 JSON 配置编辑、带确认的显式 Cleanup／Uninstall hook）与 **Storage & DAO**（`GET /api/web/dao`，提供方、需求／能力及受托保留策略的暂停／恢复／立即清理）。

## 内置插件模块

### Reader（`lazytuihub.plugin.tuihub.articles`）

Reader 位于 `plugins/LazyTuiHub.Plugin.TuiHub.Articles/web`，调用 Articles Proto JSON 路由（`/v1/articles`、`/v1/articles:summarize`、`:markRead`、`:markUnread`），并在 `context.activePluginIds` 包含 `lazytuihub.plugin.tuihub.rss` 时调用 RSS 路由（`/v1/feeds`、`:refresh`、`:checkFeedAccess`）。停用 RSS 后干净隐藏订阅管理入口，已存文章仍可正常阅读。

模块提供随容器宽度自适应的三栏阅读台（宽／中／窄）、向宿主侧栏同步未读计数的智能分组（Unread、Today、All articles）、服务端检索与游标续载，以及显式非自动标读语义（在未读视图标读后保持当前文章继续可读）。正文 HTML 经浏览器原生 `DOMParser` 白名单清洗后直接挂载安全 DOM 节点（零 `dangerouslySetInnerHTML`，移除脚本、内联样式、iframe、表单与危险协议）。

### Games（`lazytuihub.plugin.tuihub.games`）

Games 位于 `plugins/LazyTuiHub.Plugin.TuiHub.Games/web`，调用 `/api/plugins/lazytuihub.plugin.tuihub.games/*`（含返回 `{ id, name, description }` 扫描器描述的 `/overview` 以及在单事务内接受 `{ title, categories, fields }` 的 `PATCH /games/{id}/fields`）。构建前运行 `mise run setup:datasets` 准备官方离线识别规则与跨站 ID 数据集。[游戏库 Note](../../.agents/notes/2026-11-23-mvp-games.zh.md)

模块提供范围／来源导航（向宿主侧栏同步 `needsMatch` 角标）、**Sources & Folders** 主画布视图（账户同步、RSS 激活时关注游戏新闻、保留快照断开账户、目录重扫／移除及离线 SQLite 目录状态）、响应式 2:3 海报网格（含同行对齐与缺图占位）与 Spectrum 2 `TableView` 切换，以及防过期异步覆写的可折叠右侧检查器（展示本地安装、在线持有与逐字段来源／恢复上游值）。六个独立弹窗覆盖新增游戏、连接账户（掩码令牌及 `202 pending` Steam OpenID 轮询）、扫描本地目录（通过 `context.browseDirectory()` 调用宿主 `/api/web/fs` 选择器）、识别匹配目录、编辑元数据与观察记录迁移／拆分。

## 编写插件 Web 模块

| 范围 | 维护方 |
| --- | --- |
| 集中式 Vite、Biome、TypeScript 配置与 `PluginMountContext` 类型 | `.agents/web/`、根目录 `biome.json`、`tsconfig.json`、`pnpm-workspace.yaml` |
| 静态资源托管（`WebAssetStore`）、ETag／304、认证边界、SSE 与 `/api/web/*` | `src/LazyTuiHub.Web/` 与 `src/LazyTuiHub/Access/AccessHosting.cs` |
| 插件清单 `webEntry`、`LazyTuiHub.WebUi/*` 嵌入与 `RequireWebAssets` 门禁 | `src/LazyTuiHub.Sdk/build/LazyTuiHub.Sdk.targets` |
| 独立自包含插件 ESM 产物与插件 HTTP 路由 | `plugins/<PluginProject>/web/` 与 `PluginRegistration.MapEndpoints` |

为插件增加 Web UI 的步骤：

1. 在插件的 `Server` 入口通过 `registration.Pages.Add(new DeclaredPage(id, title, icon, requiredReadResource, order))` 声明页面，通过 `registration.MapEndpoints` 在 `/api/plugins/<pluginId>/*` 映射自有端点，并在需要目录浏览时向 `registration.FilesystemBrowsePermissions` 注册授权资源（使 `LazyTuiHub.Web` 不硬编码任何插件 ID）。插件私有文件存放在 `registration.PluginDataDirectory` 下；注册 `HttpClient` 或 `HttpMessageHandler` 时必须使用带键服务（`PluginRuntime` 会拒绝未带键的 BCL 传输服务注册）。
2. 新建精简的 `web/package.json` 与 `web/src/index.tsx`（不放置单插件 `vite.config` 或 `tsconfig`），导出符合 [@lazytuihub/plugin-contract](../../.agents/web/plugin-contract.d.ts) 的 `mount(container: HTMLElement, context: PluginMountContext)`。官方内置插件采用 React 19 + `@react-spectrum/s2` + `@tanstack/react-query` + `zustand`，第三方插件可自由使用任意 Web 框架或原生 DOM。
3. 遵守结构化防冲突约束：每次 `mount()` 创建独立的 `QueryClient` 与状态 store 并在 `unmount()` 释放；在 `update()` 期间保持稳定的 `context` 对象引用；偏好仅通过 `context.storage` 持久化（不使用原始 `localStorage`）；路由经 `context.navigation`；请求经绑定 `context.signal` 的 `context.api`（`fetch`／`fetchJson`）；快捷键仅经 `context.shortcuts.register` 注册；事件经 `context.events` 订阅；在容器内挂载同步自 `context.theme` 的 Spectrum `<Provider elementType="div">`，并将自定义 CSS 变量限定在插件根选择器而非 `:root`。
4. 不得打包专有的 `Adobe Clean` 字体或引入外链字体 CDN；`.agents/web/vite.shared.mjs` 中的 `stripAdobeFontsPlugin()` 强制使用系统与开源字体栈。

## 验证交付

```sh
mise run check:web
mise run test
mise run check
```

按 [UI 验证指南](web-ui-review.zh.md)核对真实浏览器流程、中文输入法、明暗主题与无障碍体验。
