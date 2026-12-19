---
status: proposed
category: architecture
---
# MVP 内嵌纯 Web 前端与插件 UI 架构

[English](2026-12-11-mvp-web-frontend.en.md) | 中文

## 有效契约与边界

本决策用由现有 .NET 10 宿主直接托管的内嵌纯 Web 前端（[LazyTuiHub.Web](../../src/LazyTuiHub.Web/)）取代已否决的 [Avalonia Universal UI 提案](2026-12-08-mvp-avalonia-universal-ui.zh.md)。架构面向多年低维护生命周期，直接复用成熟浏览器引擎的排版、字体整形、中日韩输入法、剪贴板与无障碍能力，同时保持 Windows 7 SP1 x64 作为无头 `--worker=true` 与 CLI 兼容下限（[CLI 与 Windows 7](2026-11-23-mvp-win7-cli.zh.md) · [.NET 工具链与发布交付](2026-12-12-dotnet-toolchain-delivery.zh.md)）。

### 四象限协议、托管与鉴权

本地（`mise run run`，默认 `http://127.0.0.1:5170`）与远程 HTTPS 工作区共用标准 HTTP/JSON + SSE 协议，零专有 WebView JS 桥接（[API 传输与路由](2026-12-16-api-transport-and-routing.zh.md)）。工作节点模式（`--worker=true`）绝不映射 Web 外壳或 `ControlService`。

| 象限 | 路径模式 | 职责与鉴权边界 |
| --- | --- | --- |
| 宿主前端 | `/`、`/assets/*`、`/open`、`/nodes`、`/workflows`、`/operations`、`/settings` | 内嵌宿主 SPA（`LazyTuiHub.WebShell/*`），提供 `GET`/`HEAD` SPA 回退与强 SHA-256 `ETag`/`304`；`/open?uri=...` 将 `lazytuihub://...` 资源深链桥接至 SPA。`Access:Enabled=true` 时允许未认证访问（仅含代码，不含工作区数据）。 |
| 宿主后端 API | `/api/v1/*`、`/api/v1/events` | Proto + Google AIP 的 `SessionService`、`WorkerService` 与 `ControlService`（含 `ClientAuthDescriptor` 的状态探针、含 `accessibleSpaces` 与 `resourceLinks` 的启动引导、数据空间创建、全局工作区搜索、账户／用户／API 密钥／设备／授权管理、集群、工作流、插件、DAO、能力、目录浏览），以及 `/api/v1/events` SSE 事件流。[AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs) 在本地模式经内置 `local` 提供方执行（支持 `X-LazyTuiHub-Space`），在 `Access:Enabled=true` 时强制要求 HTTPS（明文返回 `403`）、可插拔 `IAuthProvider` 鉴权（Bearer 会话／`lthk_*` API 密钥／可信 ForwardAuth／插件提供方）、可选 `X-LazyTuiHub-Space` 与 `Cache-Control: no-store`，仅放行 `POST /api/v1/sessions:authenticateUser`（含 gRPC 路径）与 `GET`/`HEAD /api/v1/workspace:inspectWorkspaceStatus`。 |
| 插件前端 | `/plugins/{pluginId}/{pageId}/*`、`/plugins/{pluginId}/assets/*` | SPA 插件页面路由（`"assets"` 为保留字，由 `PluginRuntime.ValidateContributions` 拒绝）与仅激活插件可访问的内嵌静态产物（`LazyTuiHub.WebUi/*` 经 `WebAssetStore` 提供，停用或缺失返回 `404`，绝不回退 SPA）。 |
| 插件后端 API | `/api/plugins/{pluginId}/*` | 经 `PluginEndpoints`（`PluginRegistration.MapEndpoints`）挂载。暴露 HTTP 接口的官方插件（`Rss`、`Articles`、`Calendar`、`Games`、`Gallery`、`Audio`）统一在 `/api/plugins/{pluginId}/v1/*` 使用 Proto + Google AIP（并可附带 `/media/*` 流媒体／缩略图路由）；第三方插件不限 API 格式，并自动继承 HTTPS／Bearer（或单资源签名 `?ticket=`）鉴权与激活态 `404`。 |

### 单 DLL 交付、原生 DOM 挂载契约与技术栈

- **内嵌打包**：`LazyTuiHub.Web.csproj` 嵌入宿主 `web/dist/**/*`（`LazyTuiHub.WebShell/*`），`LazyTuiHub.Sdk.targets` 嵌入插件 `web/dist/**/*`（`LazyTuiHub.WebUi/*`）并在 `plugin.json` 写入 `webEntry`（[Web 工具链与静态检查](2026-12-12-web-toolchain-and-lint.zh.md)）。开发宿主前端时可用 `LAZYTUIHUB_WEB_DEV_ROOT` 直接读取磁盘产物而无需重编 C#，或以 `LAZYTUIHUB_API_TARGET=http://127.0.0.1:5170` 启动 Vite 开发服务器。
- **框架无关插件契约**：[plugin-contract.d.ts](../../.agents/web/plugin-contract.d.ts)（`@lazytuihub/plugin-contract`）定义 `mount(container: HTMLElement, context: PluginMountContext)`，返回 `PluginMountHandle`（`{ unmount(), update?(context) }`）或清理函数。`context` 在整个挂载期保持稳定对象引用，通过实时 getter 暴露 `reducedMotion`、`accessEnabled`、`session`、`activePluginIds`，通过实时 `SubscribableValue` 通道提供 `theme`、`locale`，并提供 `signal`、`storage`、`navigation`、`shortcuts`、`events`、`api`（抛出携带 AIP-193 `google.rpc.ErrorInfo` `reason`/`domain`/`metadata` 的 `PluginApiError`）、`media`（与业务领域无关的宿主跨页持久 `<audio>` 队列控制器，支持 `[startSec, endSec)` CUE 切片、睡眠定时、倍速、`MediaSession` 与底部 `GlobalMediaBar`，并在注销、切账号或归属插件停用时清空）、`notify`、`browseDirectory`、`setPageBadge` 与 `openResource`（跨激活插件与数据空间解析 `lazytuihub://...` 资源深链，并在 `?node=` 不匹配时给出提示）。各插件打包为独立自包含 ESM（`dist/index.js` + `dist/style.css`），宿主与插件间零共享 React／状态运行时；第三方插件可自由选用任意前端框架或原生 DOM。
- **`context.api` 路径解析与 Proto3 JSON 归一化**：不以 `/` 开头的相对路径（如 `'v1/games'` 或 `'custom'`）相对 `/api/plugins/{pluginId}/` 解析；以 `/` 开头的根相对路径（如 `'/api/plugins/<other>/v1/...'` 或 `'/api/v1/...'`）相对宿主源解析。因 `Grpc.JsonTranscoding` 采用 Proto3 规范 JSON（省略 `false`、`0`、`""`、`[]`、`{}`），TypeScript 客户端必须显式补全缺省字段。
- **官方 Web 技术栈**：React 19（`babel-plugin-react-compiler`）、Adobe Spectrum 2（`@react-spectrum/s2` 配合 `unplugin-parcel-macros`、`lightningcss` 与 `stripAdobeFontsPlugin()`，确保零 Adobe Clean 字体与零 `use.typekit.net` 请求）、`react-intl`（各产物独立挂载 `<IntlProvider>` 与扁平 ICU MessageFormat JSON 词条 `en-US`／`zh-CN`，编译期双向键校验，零全局 `FormatjsIntl` 类型扩展）、`@xyflow/react`（按需加载的宿主工作流画布）、`@tanstack/react-query` 与 `zustand`。
- **双语 Web UI 国际化（`en-US` / `zh-CN`，零后端翻译运行时）**：宿主与官方插件均在客户端本地化界面文案、`Intl` 日期／数字／排序格式及结构化 AIP-193 `google.rpc.ErrorInfo`（`reason`）错误码。语言偏好（`跟随系统`、`简体中文`、`English`）持久化在宿主 `localStorage`，跟随系统时按 `navigator.languages` 优先级解析，实时同步 `<html lang>` 并经 `context.locale: SubscribableValue<string>` 推送至已挂载插件而无需重新挂载。插件可通过 `DeclaredPage.LocalizedTitles`（Proto 中的 `map<string, string> localized_titles`）提供本地化侧栏标题；后端不引入 `.NET .resx` 或 `Accept-Language` 中间件，CLI 帮助、动态反射的 `[Capability]` 元数据、服务端日志与原始运行诊断保持稳定英文。

### 结构化防冲突隔离

| 层级 | 防冲突机制 |
| --- | --- |
| C# 存储、DI 与 HTTP | `DaoNames` 为 SQL 表加插件命名空间；`PluginDataDirectory` 将文件隔离在 `<workspace>/plugin-data/<pluginId>`；`PluginRuntime.ConfigurePlugin` 拒绝未带 Key 的 `HttpClient`/`HttpMessageHandler`；`FilesystemBrowsePermissions` 授权 `/api/v1/filesystem:browse` 而不在宿主硬编码插件 ID；后端路由隔离在 `/api/plugins/{pluginId}/*`；静态产物仅在激活时经 `/plugins/{pluginId}/assets/*` 提供；`IWebEventBroadcaster` 为每条 SSE 信封附带 `pluginId`。 |
| Web 状态与生命周期 | 每个插件运行于独立 ESM 闭包，每次 `mount()` 创建全新 `QueryClient` 与 Zustand store 并在 `unmount()` 释放；`context.signal` 在卸载、切页或登出时自动中止未完成请求。 |
| Web 存储、路由、快捷键、语言与主题 | `context.storage` 自动加前缀 `lth:{clusterId}:{pluginId}:`（严禁直写 `localStorage`）；`context.navigation` 将子路由限定在 `/plugins/{pluginId}/{pageId}`；`context.shortcuts` 仅在前台激活且无输入焦点、IME 组合或宿主顶层弹窗时触发；`context.events` 按 `pluginId` 预过滤；每个插件在自身容器内挂载实时同步 `context.theme` 与 `context.locale` 的 Spectrum `<Provider elementType="div">` 与独立 `<IntlProvider>`，并将自定义 CSS 变量限定于插件根选择器而非 `:root`。 |

### Spectrum 2 与跨包 React Aria 运行时陷阱

所有官方宿主与插件 UI 必须严格遵守以下已验证约束：

1. **绝不在含 `<ButtonGroup>` 的 `<Dialog>` 上设置 `isDismissible`**：Spectrum 2 `<Dialog>` 在开启 `isDismissible` 时会隐藏 `ButtonGroupContext`，导致操作按钮消失。带操作按钮的弹窗必须使用 `<ButtonGroup>` 内的显式取消／关闭按钮，`isDismissible` 仅用于无底部按钮的弹层（如 `GlobalSearchDialog` 全局搜索弹层）。
2. **保持 `<ButtonGroup>` 为 `<Dialog>` 的直接子节点**：将 `<ButtonGroup>` 嵌套进 `<Content>` 会破坏 Spectrum 2 插槽布局与底部对齐。
3. **不在 `<Dialog><Content>` 内使用 Spectrum `<Heading>`**：Spectrum `<Dialog>` 会把 `<Heading>` 路由至弹窗头部插槽，正文分组标题应使用语义化 `<h3>` / `<h4>`。
4. **为宿主顶层弹窗添加 `data-react-aria-top-layer="true"`**：因宿主与插件各自打包独立的 React Aria 实例，在插件弹窗之上打开宿主弹窗（如经 `context.browseDirectory()` 打开 `DirectoryBrowserDialog`，或经 `Cmd/Ctrl+K` 打开 `GlobalSearchDialog`）时，若未标记 `data-react-aria-top-layer="true"`，插件侧 `ariaHideOutside` 会把宿主弹窗子树置为 `inert` 导致交互死锁。
5. **向 Spectrum 2 字符串属性传入纯 `string`**：`aria-label`、`label`、`placeholder`、`description`、`title` 与 `textValue` 等属性必须接收来自 `formatMessage` 的纯字符串，绝不传入 JSX `<FormattedMessage />`。

## 关键设计取舍

- **宿主与插件独立演进节奏**：宿主与插件产物完全自包含，使宿主外壳与原生挂载契约保持保守稳定，同时官方插件可独立高频迭代而无需联动重编宿主。
- **已交付模块**：
  - **宿主外壳（`src/LazyTuiHub.Web/web`）**：基于 `ClientAuthDescriptor` 的登录门禁（`none` / `form` / `redirect`）、带动态 `DeclaredPage`、`setPageBadge`、标签页级（`sessionStorage`）多空间切换 `<Picker>`（`accessibleSpaces.length > 1` 时显示，切空间自动重新挂载插件实例）、`/open?uri=...` 深链桥接与一级导航会话级子路由记忆的可折叠侧栏（跨模块切回恢复离开前子路由，再次点击当前激活模块回到该模块根视图）、左上角**全局搜索与快速导航**（`Cmd/Ctrl+K`，`GlobalSearchDialog`：客户端即时匹配模块／系统／设置页面、直接输入 `lazytuihub://...` 资源 URI 跨空间跳转并在 `?node=` 不匹配时提示、经 `GET /api/v1/workspace:query` 聚合跨插件数据并解析 `resourceUri` 深链直达规范子路由，开启开发者模式时支持 `>` 前缀快速跳转 `/operations/{group}/{action}` 与 `/workflows/{workflow}`）、节点监控（`/nodes`）、将 `/workflows/{workflow}` 与 `/operations/{group}/{action}` 合并为单一侧栏入口的**三栏统一开发者调试台**（`DeveloperInspectorView`，由设置中默认关闭的**开发者模式**开关控制，无二级页面 Tab：连续 `48px` 顶栏、可折叠调宽的统一操作／工作流目录栏、统一参数／边界输入表单与结果控制台，以及左右同屏可折叠的 `@xyflow/react` 拓扑与节点级实时 `NodeProgress` 轨迹画布）、`DirectoryBrowserDialog`，以及统一设置（`/settings/{appearance|account|plugins|storage}` 支持 `push` 历史导航，含外观与开发者模式、账户与权限——提供数据空间新建／切换、限权 `lthk_*` API 密钥签发与吊销、密码用户创建、设备归属指派及用户／组级 Allow／Deny 账户根 URI 授权管理、无损插件管理、存储与 DAO 迁移轨道及保留清理）。
  - **Reader（`plugins/LazyTuiHub.Plugin.TuiHub.Articles/web`）**：调用 Articles（`/api/plugins/lazytuihub.plugin.tuihub.articles/v1/*`）及激活时的 RSS（`/api/plugins/lazytuihub.plugin.tuihub.rss/v1/*`）；基于 `context.navigation` 的双向子路由（`/unread`、`/today`、`/all`、`/feeds/{feedId}`、`/sources/{source}` 及 `/articles/{articleId}` 走 `push`，防抖 `?q=` 走 `replace`）；容器响应三栏阅读台与连续 `48px` 顶栏基准，支持无重排动画折叠来源栏（`overflow: clip` + 固定内宽）、双有界拖拽分隔条（`来源 | 列表` 与 `列表 | 正文`，含 `context.storage` 偏好宽度持久化与画布预算等比让渡／无损回弹）、对称抽屉与保留滚动位置的移动端平滑主从推入、未读视图标读后保持当前文章继续可读的显式非自动已读语义，以及基于原生 `DOMParser` 白名单的 HTML 净化（零 `dangerouslySetInnerHTML`、脚本、内联样式、iframe、表单或不安全协议）。
  - **Games（`plugins/LazyTuiHub.Plugin.TuiHub.Games/web`）**：调用 `GamesService`（`/api/plugins/lazytuihub.plugin.tuihub.games/v1/*`）；基于 `context.navigation` 的双向子路由（`/all`、`/installed`、`/online`、`/needs-match`、`/connections/{id}`、`/sources` 走 `push`，右侧详情选中 `?game=` 与筛选排序 `?q=&category=&provider=&sort=` 走 `replace`）；容器响应 `wide`／`medium`／`mobile` 三栏工作区与贴合单线分隔主舞台，提供无重排动画折叠与可调宽的左侧范围／来源导航（含 `needsMatch` 角标）及右侧防过期异步检查器（`480 px` 主架下限、等比让渡／无损回弹）、书架与 Sources & Folders 统一顶栏、滑块式三模式视图切换（固定 `184 px` 海报、固定 `120 px` 精简小图与 Spectrum `TableView`）、对称抽屉与移动端底部详情面板及紧凑筛选工具栏，以及全部六个弹窗（[Games Note](2026-11-23-mvp-games.zh.md)）。
  - **Calendar（`plugins/LazyTuiHub.Plugin.TuiHub.Calendar/web`）**：调用 `CalendarService`（`/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/*`）；基于 `context.navigation` 的双向子路由（`/{day|week|month|year}/{YYYY-MM-DD}` 走 `push`，右侧日程选中 `?event=` 与防抖 `?q=` 走 `replace`，支持刷新与后退完整还原日程实例）；纯标准 RFC 5545 事件模型、交互式迷你月历与四组图层（本地、CalDAV、订阅、插件日历）、共享年度缓存、日期定位、日周时间轴和月年网格、桌面／平板／移动端响应式抽屉与详情底部面板（含移动端月视图点状网格与当日日程列表）及全部 Spectrum 2 弹窗（[Calendar Note](2026-12-12-mvp-calendar.zh.md)）。
  - **Gallery（`plugins/LazyTuiHub.Plugin.TuiHub.Gallery/web`）**：调用 `GalleryService`（`/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/*`）与签名 `/media/*` 路由；子路由（`/{all|local|online|sets|needs-match|favorites|origins}` 与 URL 同步的 `?item=&q=&aspect=&category=&creator=&tag=&game=&origin=&sort=&grid=`）、三栏 Spectrum 2 工作区、核心机制导航与动态 `分类` 胶囊、`来源与账号`（本地目录、Danbooru 等在线账号与已启用资料库）、保比例瀑布流（主色调占位）、网格、`TableView`、顶栏 5×5 **色彩构图** Popover（18 色固定语义色板、键鼠／触屏涂抹擦除、联动画幅比例形变、外部高亮胶囊与一键清除、自动接管与恢复「构图匹配度」排序及多页套图 `P{n}` 命中页角标）、检查器 `自动匹配`／`匹配资料库`／观测与覆盖展示／开放式 `分类` 编辑、多页灯箱（`ArrowLeft`/`ArrowRight`/`Escape` 与 `1:1` 缩放）、多选合并套图与关联游戏选择（[Gallery Note](2026-12-14-mvp-gallery.zh.md)）。
  - **Audio（`plugins/LazyTuiHub.Plugin.TuiHub.Audio/web`）**：调用 `AudioService`（`/api/plugins/lazytuihub.plugin.tuihub.audio/v1/*`）与 HTTP `206` Range `/media/*` 路由；子路由（`/{all|continue|local|online|needs-match|favorites|origins}` 与 `?work=`）、三栏 Spectrum 2 工作区、核心机制导航与动态 `分类` 胶囊、`来源与账号`（本地目录、Bangumi／MusicBrainz 在线账号与已启用资料库）、可一键播放的自定义播放列表（`▶`）、上下分区中栏（上方作品书架与下方即时可见的作品详情／嵌套 `WAV · No-SE` 版本切换／`自动匹配`／`匹配资料库`／驱动宿主 `context.media` 实现跨页不间断播放的多碟与虚拟 CUE 音轨表），以及右侧同步高亮且点击跳转的 `.lrc`/`.vtt`/`.srt` 台本阅读器、小册子浏览与观测／覆盖资料面板（[Audio Note](2026-12-14-mvp-audio.zh.md)）。

## 验证清单与开放范围

自动化检查（`mise run check:web`、`mise run build`、`mise run test`、`mise run check`）验证 Biome、`tsc --noEmit`、产物字体／ESM 洁净度及 `tests/LazyTuiHub.Tests/Web/` HTTP／嵌入／鉴权测试，但**绝不能替代真实浏览器验证**。

涉及 UI 改动时，启动 `mise run run`（以及／或 `Access:Enabled=true` HTTPS），打开浏览器 DevTools 逐项核对：
- **认证、语言、主题与外壳**：本地直连与 HTTPS 登录（`/api/v1/workspace:inspectWorkspaceStatus` -> `POST /api/v1/sessions:authenticateUser`）、账户头切换、会话过期恢复、注销（`POST /api/v1/sessions:revokeSession`）、SSE 实时状态（`/api/v1/events`）、侧栏折叠、明暗与减弱动效切换、实时 `en-US` / `zh-CN` 切换（不刷新同步 `<html lang>`、本地化 `DeclaredPage` 标题、宿主页面与已挂载插件 `context.locale`，以及刷新持久化）、**0 条 `@formatjs/intl` / `react-intl` 控制台警告**，以及对 `use.typekit.net` 请求为 **0**。
- **节点（`/nodes`）**：主节点资源／操作、从节点在线／离线状态灯、广告资源、导出操作、不可达诊断与手动刷新。
- **全局搜索（`Cmd/Ctrl+K`）**：在插件之上打开不触发 `inert` 死锁、抑制插件快捷键与 CJK 输入法候选回车，即时筛选模块／系统／设置页面，通过 `GET /api/v1/workspace:query` 聚合激活插件搜索结果并经 `context.navigation` 深链定位到 Reader、Games、Calendar 对应条目，开发者模式开启时支持 `>` 前缀快速跳转能力与工作流。
- **开发者调试台（`/workflows`、`/operations`）**：在设置开启**开发者模式**前均隐藏于侧栏（直接访问提示开启），开启后收敛为单一侧栏入口与全屏三栏工作台（无二级页面 Tab）：左栏统一搜索筛选所有工作流与能力操作分组；中栏统一承载类型化参数表单（`text`、`number`、`boolean`、`enum`、`secret`、`dataLossNotice` 或工作流边界输入表单）与结构化执行输出；右栏左右同屏可折叠展示只读 `@xyflow/react` 拓扑，并在执行工作流或能力触发内部工作流时将 `NodeProgress` 状态与实例直接叠加到 DAG 节点上（纯本地操作明确显示直连本地诊断，不提供图编辑与保存）。
- **设置（`/settings`）**：外观、语言与开发者模式持久化、账户与权限管理（激活的认证／权限提供方标签、本地与认证模式通用数据空间新建与标签页级侧栏切换隔离、会话注销、当前会话编译授权表，以及 `Access:Enabled=true` 下的限权 API 密钥签发／吊销、密码用户创建、设备归属指派与用户／组级 Allow／Deny 结构化 URI 授权／收回）、无损插件启停与重启提示、JSON 设置编辑、Cleanup／Uninstall 确认弹窗及存储与 DAO 迁移轨道／保留暂停／恢复／清理。
- **Reader**：宽／中／窄三栏响应、无重排动画折叠来源栏、双分隔条调宽（偏好持久化、窄屏预算让渡、无损回弹、双击重置）、对称抽屉与保留滚动位置的移动端主从推入、侧栏未读角标、订阅新增／重命名／刷新／退订（首抓失败可重试；退订保留文章）、停用 RSS 优雅降级、显式非自动已读、安全 HTML 渲染及在输入／IME 下避让的快捷键（`M`、`j`/`k`、`Mod+B`、`Mod+F`、`Escape`）。
- **Games**：宽／中／移动端三栏响应、无重排动画折叠与可调宽的左右侧栏（`480 px` 书架下限、等比让渡／无损回弹、双击重置）、对称抽屉与 `390px` 移动端底部详情面板及紧凑筛选工具栏（零横向溢出）、范围／来源导航与 `needsMatch` 角标、Sources & Folders 统一顶栏、滑块式三模式切换（固定 `184 px` 海报、固定 `120 px` 精简小图、`TableView`）且桌面／平板缩放与侧栏动画零宽度抖动、长标题／缺图 2:3 海报对齐、`TableView` 右对齐 `tabular-nums`、防过期异步检查器与逐字段来源／一键恢复、快捷键（`Mod+1`/`Mod+2`/`Mod+3`/`Mod+B`/`Mod+I`/`Mod+F`/`Escape`），以及全部六个弹窗（含 `DirectoryBrowserDialog` 在 `ScanDirectoryDialog` 之上正常交互）。
- **Calendar**：侧栏 `<Calendar />` 图标与双语标题、纯标准 RFC 5545 本地与重复事件在日／周／月／年四视图下的增删改与日期和日程定位（含快速连续切换、减少动态效果和跨日实例）、CalDAV 发现与双向 `PUT` 同步、`.ics` 订阅刷新与导入导出、插件日历实时 SSE 联动、`390px` 移动端适配（零横向溢出、侧边抽屉、月视图当日日程列表、详情底部面板、弹窗适配）、触摸横滑及快捷键（`T`、`D`/`W`/`M`/`Y`、`ArrowLeft`/`ArrowRight`、`N`）。
- **Gallery 与 Audio（`GlobalMediaBar`）**：扫描示例图库（含 `.webp`）与音频目录，核对 `来源与账号`（已注册扩展扫描器、在线账号提供方与资料库状态）、瀑布流／网格／表格与灯箱（`ArrowLeft`/`ArrowRight`、`1:1` 缩放）、明暗主题与 `zh-CN`/`en-US` 下的 5×5 色彩构图 Popover（涂抹／擦除、联动侧栏与 `?aspect=` 的画幅形变、自动接管与恢复「构图匹配度」排序、外部高亮胶囊与一键 `×` 清除及 `?q=` + `?grid=` 刷新持久化）、音频库上下分区中栏（书架与即时可见详情／嵌套 `WAV · No-SE` 版本切换）、创建并一键播放播放列表（`▶`）、`.lrc` 同步台本点击定位，以及从音频库切往图库和游戏库时 `GlobalMediaBar` 持续播放不中断。
- **明暗主题、CJK 输入法与无障碍**：双配色核对、键盘焦点流转、弹窗焦点约束、真实中／日文输入法组合（候选回车不误触发搜索或快捷键）与读屏导航。

汇报时须如实列出实际浏览器、操作系统、配色模式、已测流程及任何失败或局部复跑范围。
