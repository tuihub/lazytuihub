---
status: proposed
category: architecture
---
# MVP embedded pure Web frontend and plugin UI architecture

English | [中文](2026-12-11-mvp-web-frontend.zh.md)

## Effective contract and boundaries

This decision replaces the rejected [Avalonia Universal UI proposal](2026-12-08-mvp-avalonia-universal-ui.en.md) with an embedded pure Web frontend served directly by the .NET 10 host ([LazyTuiHub.Web](../../src/LazyTuiHub.Web/)). It optimizes for a multi-year low-maintenance lifecycle using mature browser engines for layout, text shaping, CJK IME, clipboard, and assistive technology, while keeping Windows 7 SP1 x64 as the headless `--worker=true` and CLI floor ([CLI and Windows 7](2026-11-23-mvp-win7-cli.en.md) · [.NET toolchain and release delivery](2026-12-12-dotnet-toolchain-delivery.en.md)).

### 4-quadrant protocol, hosting, and auth

Local (`mise run run`, default `http://127.0.0.1:5170`) and remote HTTPS workspaces share one standard HTTP/JSON + SSE protocol with zero proprietary WebView JS bridges ([API transport and routing](2026-12-12-api-transport-and-routing.en.md)). Worker mode (`--worker=true`) never maps the Web shell or `ControlService`.

| Quadrant | Path pattern | Responsibility & auth boundary |
| --- | --- | --- |
| Host Frontend | `/`, `/assets/*`, `/nodes`, `/workflows`, `/operations`, `/settings` | Embedded Host SPA (`LazyTuiHub.WebShell/*`) with `GET`/`HEAD` SPA fallback and strong SHA-256 `ETag`/`304`. Public when `Access:Enabled=true` (code only, never workspace data). |
| Host Backend API | `/api/v1/*`, `/api/v1/events` | Proto + Google AIP `SessionService`, `WorkerService`, and 19-RPC `ControlService` (status, bootstrap, cluster, workflows, plugins, DAO, capabilities, filesystem browse), plus SSE push stream `/api/v1/events`. Under `Access:Enabled=true`, [AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs) enforces HTTPS (`403` on plain HTTP), Bearer token, optional `X-LazyTuiHub-Account`, and `Cache-Control: no-store` on all routes except `POST /api/v1/sessions:authenticateUser` (and gRPC path) and `GET`/`HEAD /api/v1/workspace:inspectWorkspaceStatus`. |
| Plugin Frontend | `/plugins/{pluginId}/{pageId}/*`, `/plugins/{pluginId}/assets/*` | SPA plugin page routes (`"assets"` is reserved and rejected by `PluginRuntime.ValidateContributions`) plus active-only embedded static bundles (`LazyTuiHub.WebUi/*` via `WebAssetStore`, returning `404` when disabled or missing, never SPA fallback). |
| Plugin Backend API | `/api/plugins/{pluginId}/*` | Mounted via `PluginEndpoints` (`PluginRegistration.MapEndpoints`). Official plugins (`Core`, `Rss`, `Articles`, `Calendar`, `Games`) expose Proto + Google AIP under `/api/plugins/{pluginId}/v1/*`; third-party plugins have unrestricted API format while inheriting HTTPS/Bearer auth and active-only `404`. |

### Single-DLL delivery, native DOM mount contract, and stack

- **Embedded packaging**: `LazyTuiHub.Web.csproj` embeds host `web/dist/**/*` (`LazyTuiHub.WebShell/*`) and `LazyTuiHub.Sdk.targets` embeds plugin `web/dist/**/*` (`LazyTuiHub.WebUi/*`) with `webEntry` in `plugin.json` ([Web toolchain and linting](2026-12-12-web-toolchain-and-lint.en.md)). During host frontend iteration, use `LAZYTUIHUB_WEB_DEV_ROOT` to serve disk assets without recompiling C#, or run Vite dev server with `LAZYTUIHUB_API_TARGET=http://127.0.0.1:5170`.
- **Framework-agnostic plugin contract**: [plugin-contract.d.ts](../../.agents/web/plugin-contract.d.ts) (`@lazytuihub/plugin-contract`) defines `mount(container: HTMLElement, context: PluginMountContext)` returning `PluginMountHandle` (`{ unmount(), update?(context) }`) or a cleanup function. `context` keeps stable object identity across updates with live getters (`reducedMotion`, `accessEnabled`, `session`, `activePluginIds`), live `SubscribableValue` channels (`theme`, `locale`), and `signal`, `storage`, `navigation`, `shortcuts`, `events`, `api` (throwing `PluginApiError` with AIP-193 `google.rpc.ErrorInfo` `reason`/`domain`/`metadata`), `notify`, `browseDirectory`, and `setPageBadge`. Each plugin compiles to a self-contained ESM bundle (`dist/index.js` + `dist/style.css`) with zero shared React/state runtime across the host boundary; third-party plugins may use any Web framework or vanilla DOM.
- **`context.api` resolution and Proto3 JSON normalization**: Relative URLs without a leading `/` (e.g., `'v1/games'` or `'custom'`) resolve against `/api/plugins/{pluginId}/`; root-relative URLs starting with `/` (e.g., `'/api/plugins/<other>/v1/...'` or `'/api/v1/...'`) resolve against the host origin. Because `Grpc.JsonTranscoding` uses Proto3 canonical JSON (omitting `false`, `0`, `""`, `[]`, `{}`), TypeScript API clients normalize missing default fields explicitly.
- **Official Web stack**: React 19 (`babel-plugin-react-compiler`), Adobe Spectrum 2 (`@react-spectrum/s2` with `unplugin-parcel-macros`, `lightningcss`, and `stripAdobeFontsPlugin()` ensuring zero Adobe Clean fonts or `use.typekit.net` requests), `react-intl` (isolated per-bundle `<IntlProvider>` with flat ICU MessageFormat JSON catalogs for `en-US` and `zh-CN`, compile-time bidirectional key parity, and zero global `FormatjsIntl` augmentation), `@xyflow/react` (lazy-loaded host workflow canvas), `@tanstack/react-query`, and `zustand`.
- **Bilingual Web UI i18n (`en-US` / `zh-CN`, zero backend translation runtime)**: Host and official plugins localize UI chrome, `Intl` date/number/collation formatting, and structured AIP-193 `google.rpc.ErrorInfo` (`reason`) codes client-side. Locale preference (`Follow System`, `简体中文`, `English`) persists in Host `localStorage`, follows `navigator.languages` priority in system mode, syncs `<html lang>`, and propagates live to mounted plugins via `context.locale: SubscribableValue<string>` without remounting. Plugins may declare `DeclaredPage.LocalizedTitles` (`map<string, string> localized_titles` in Proto) for localized shell navigation labels; no `.NET .resx` or `Accept-Language` middleware is added, keeping CLI help, dynamically reflected `[Capability]` metadata, server logs, and raw runtime diagnostics in stable English.

### Structural anti-collision boundaries

| Layer | Anti-collision mechanism |
| --- | --- |
| C# storage, DI & HTTP | `DaoNames` namespaces SQL tables; `PluginDataDirectory` isolates files under `<workspace>/plugins/<pluginId>`; `PluginRuntime.ConfigurePlugin` rejects unkeyed `HttpClient`/`HttpMessageHandler`; `FilesystemBrowsePermissions` authorizes `/api/v1/filesystem:browse` without hardcoded plugin IDs; routes isolate under `/api/plugins/{pluginId}/*`; static bundles serve only from `/plugins/{pluginId}/assets/*` while active; `IWebEventBroadcaster` tags every SSE envelope with `pluginId`. |
| Web state & lifecycle | Each plugin runs in its own ESM closure, creates fresh per-mount `QueryClient` and Zustand stores, and disposes both in `unmount()`. `context.signal` aborts in-flight `context.api` calls on unmount, route switch, or sign-out. |
| Web storage, routing, shortcuts, locale & theming | `context.storage` prefixes keys with `lth:{clusterId}:{pluginId}:` (never touch raw `localStorage`); `context.navigation` scopes sub-routing strictly under `/plugins/{pluginId}/{pageId}`; `context.shortcuts` fires only when foregrounded and suppresses editable inputs, IME composition, and open host modals; `context.events` pre-filters by `pluginId`; each plugin roots its own Spectrum `<Provider elementType="div">` and `<IntlProvider>` synced live from `context.theme` and `context.locale`, and scopes CSS custom properties to its plugin root selector rather than `:root`. |

### Spectrum 2 and cross-bundle React Aria runtime pitfalls

Every official Host and plugin UI module must obey these verified runtime constraints:

1. **Never put `isDismissible` on a `<Dialog>` that contains a `<ButtonGroup>`**: Spectrum 2 `<Dialog>` hides `ButtonGroupContext` whenever `isDismissible` is enabled, causing action buttons to disappear. Use explicit cancel/close buttons inside `<ButtonGroup>` for action dialogs, and reserve `isDismissible` strictly for buttonless dismissible overlays (such as the search-driven Operations Palette).
2. **Keep `<ButtonGroup>` a direct child of `<Dialog>`**: Nesting `<ButtonGroup>` inside `<Content>` breaks Spectrum 2 slot layout and footer alignment.
3. **Never place Spectrum `<Heading>` inside `<Dialog><Content>`**: Spectrum `<Dialog>` slots `<Heading>` into the dialog header; use semantic `<h3>` / `<h4>` elements for section headings inside `<Content>`.
4. **Mark Host top-layer modals with `data-react-aria-top-layer="true"`**: Because Host and plugin bundles ship independent React Aria instances, opening a Host modal (such as `DirectoryBrowserDialog` via `context.browseDirectory()` or `OperationsPalette` via `Cmd/Ctrl+K`) while a plugin modal is open causes the plugin's `ariaHideOutside` to mark the Host modal subtree `inert` unless it carries `data-react-aria-top-layer="true"`.
5. **Pass plain `string` to Spectrum 2 string props**: Props such as `aria-label`, `label`, `placeholder`, `description`, `title`, and `textValue` must receive plain strings from `formatMessage`, never JSX `<FormattedMessage />`.

## Key design trade-offs

- **Independent host/plugin release cadence**: Keeping host and plugin bundles completely self-contained lets the host shell and native mount contract evolve conservatively while plugins iterate rapidly without coordinated host rebuilds.
- **Delivered modules**:
  - **Host Shell (`src/LazyTuiHub.Web/web`)**: Sign-in gate, collapsible sidebar with dynamic `DeclaredPage` modules and `setPageBadge`, Nodes (`/nodes`), lazy `@xyflow/react` Workflows canvas (`/workflows`), `Cmd/Ctrl+K` Operations Palette & `/operations`, `DirectoryBrowserDialog`, and unified Settings (`/settings`: Appearance, Account & Grants, lossless Plugins, Storage & DAO).
  - **Reader (`plugins/LazyTuiHub.Plugin.TuiHub.Articles/web`)**: Consumes Articles (`/api/plugins/lazytuihub.plugin.tuihub.articles/v1/*`) and optional RSS (`/api/plugins/lazytuihub.plugin.tuihub.rss/v1/*` when active); container-measured 3-pane desk, explicit non-auto-read keeping open articles readable in Unread scope, and browser-native `DOMParser` whitelist sanitizer (zero `dangerouslySetInnerHTML`, scripts, styles, iframes, forms, or unsafe URLs).
  - **Games (`plugins/LazyTuiHub.Plugin.TuiHub.Games/web`)**: Consumes `GamesService` (`/api/plugins/lazytuihub.plugin.tuihub.games/v1/*`); scope/origin nav with `needsMatch` badge, Sources & Folders, 2:3 poster grid + Spectrum `TableView`, stale-async-safe Inspector, and all six dialogs ([Games Note](2026-11-23-mvp-games.en.md)).
  - **Calendar (`plugins/LazyTuiHub.Plugin.TuiHub.Calendar/web`)**: Consumes `CalendarService` (`/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/*`); interactive mini-month and 4 grouped layers (Local, CalDAV, Subscriptions, Plugin Footprints), Day/Week/Month/Year views with 12-month heatmap and Annual Achievement Chronicle, semantic & importance filters, right Inspector, and Spectrum 2 dialogs ([Calendar Note](2026-12-12-mvp-calendar.en.md)).

## Verification checklist and open scope

Automated verification (`mise run check:web`, `mise run build`, `mise run test`, `mise run check`) validates Biome, `tsc --noEmit`, bundle font/ESM hygiene, and `tests/LazyTuiHub.Tests/Web/` HTTP/embedding/auth tests, but **never substitutes for live browser verification**.

For UI changes, start `mise run run` (and/or `Access:Enabled=true` HTTPS) and verify in a real browser with DevTools open:
- **Auth, locale, theme & shell**: Local launch and HTTPS Sign-In (`/api/v1/workspace:inspectWorkspaceStatus` -> `POST /api/v1/sessions:authenticateUser`), account header switch, expired-session recovery, Sign Out (`POST /api/v1/sessions:revokeSession`), live SSE indicator (`/api/v1/events`), sidebar collapse, Light/Dark & Reduced Motion toggle, live `en-US` / `zh-CN` switching (updating `<html lang>`, localized `DeclaredPage` titles, Host views, and mounted plugins via `context.locale` without reload, plus reload persistence), **0 `@formatjs/intl` / `react-intl` console warnings**, and **0 requests to `use.typekit.net`**.
- **Nodes (`/nodes`)**: Primary resources/operations, peer online/offline status lights, advertised resources, exported operations, unreachable diagnostics, and refresh.
- **Workflows (`/workflows`)**: Lazy `@xyflow/react` load, adding registered nodes, dragging, connecting/deleting typed ports, editing JSON settings (`nodrag nowheel`) without dragging nodes, missing-plugin/peer diagnostics, save, and execution outputs.
- **Operations (`Cmd/Ctrl+K`, `/operations`)**: Opens above plugins without `inert` deadlock, suppresses plugin shortcuts, renders typed params (`text`, `number`, `boolean`, `enum`, `secret`) & `dataLossNotice`, masks secrets, displays execution result/outputs/notifications.
- **Settings (`/settings`)**: Appearance and Language persistence, Account & Grants URI table, lossless plugin enable/disable with restart notice, JSON settings edit, Cleanup/Uninstall confirmations, and DAO retention Pause/Resume/Clean.
- **Reader**: Wide/medium/narrow 3-pane layout, sidebar unread badge, Add/Rename/Refresh/Unsubscribe feed (failed initial fetch retryable; unsubscribe keeps articles), graceful RSS-disabled degradation, explicit non-auto-read, sanitized HTML, and shortcuts (`M`, `j`/`k`, `Mod+F`, `Escape`) suppressed in inputs/IME.
- **Games**: Scope/origin nav & `needsMatch` badge, Sources & Folders, aligned 2:3 poster rows with long titles/missing covers, `TableView` right-aligned `tabular-nums`, stale-async-safe Inspector with provenance & override restore, and all six dialogs (including `DirectoryBrowserDialog` opening cleanly above `ScanDirectoryDialog`).
- **Calendar**: Sidebar `<Calendar />` icon & localized title, local calendar and recurring/milestone event CRUD across Day/Week/Month/Year views, CalDAV account discovery and two-way `PUT` sync, `.ics` subscription refresh & import/export, live SSE cross-plugin footprints under Plugin Footprints and Year Chronicle/Heatmap, semantic & importance filters, and shortcuts (`T`, `D`/`W`/`M`/`Y`, `ArrowLeft`/`ArrowRight`, `N`).
- **Light/Dark, CJK IME & accessibility**: Both color schemes, keyboard focus traversal, modal focus trap, real Chinese/Japanese IME composition (Confirm/Enter must not trigger shortcuts/search), and screen-reader navigation.

Always report the actual browser, OS, color scheme, and journeys exercised alongside any failures or partial reruns.
