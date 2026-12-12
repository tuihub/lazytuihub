---
status: proposed
category: architecture
---
# MVP embedded pure Web frontend and plugin UI architecture

English | [中文](2026-12-11-mvp-web-frontend.zh.md)

## Stability goals and platform floor

This decision replaces the withdrawn [Avalonia Universal UI proposal](2026-12-08-mvp-avalonia-universal-ui.en.md) with an embedded pure Web frontend served directly by the existing .NET host. The design optimizes for a five-year low-maintenance lifecycle: avoiding a project-owned cross-platform widget library, eliminating custom control-skinning and manual pixel-review taxes, and relying on mature browser engines for layout, text shaping, CJK input methods, scrolling, clipboard, and assistive technology.

LazyTuiHub locks on the self-contained `.NET 10` JIT runtime under the [.NET delivery policy](2026-12-12-dotnet-delivery.en.md), upgrading runtimes only when security or platform requirements justify a change. Windows 7 SP1 x64 (with its documented prerequisites in [CLI and Windows 7 compatibility](2026-11-23-mvp-win7-cli.en.md)) remains the headless worker-node and CLI compatibility floor: `--worker=true` executes the exact same C# host and plugin `.dll` assemblies without maintaining a separate agent binary. Windows XP is explicitly out of scope. Centralized UI control runs in modern evergreen desktop/mobile browsers or thin WebViews; legacy worker devices require no local GUI renderer.

## Pure Web protocol and unified hosting

The Web frontend communicates strictly over standard HTTP/JSON and Server-Sent Events (SSE), with zero proprietary WebView JavaScript bridges:

| Surface | Path pattern | Responsibility |
| --- | --- | --- |
| Proto JSON transcoding | `/v1/*` | Existing business APIs (`SessionService`, `RssService`, `ArticleService`, etc.) shared with remote CLI and generated clients. |
| Host Web control plane | `/api/web/*` | Status (`/api/web/status`), authenticated bootstrap (`/api/web/bootstrap`, returning `accessEnabled`, `session`, `activePluginIds`, `pages`, and `cluster`), live events (`/api/web/events`), cluster nodes (`/api/web/nodes`), workflows (`/api/web/workflows`), plugins (`/api/web/plugins`), DAO retention (`/api/web/dao`), capability invocation (`/api/web/capabilities`), and controlled directory browsing (`/api/web/fs`, authorized by system operations write access or plugin-declared `PluginRegistration.FilesystemBrowsePermissions`). |
| Plugin Web endpoints | `/api/plugins/<pluginId>/*` | Plugin-owned HTTP routes mapped through `PluginRegistration.MapEndpoints`, such as `/api/plugins/lazytuihub.plugin.tuihub.games/*`. |
| Static shell and plugin assets | `/`, `/assets/*`, `/plugins/<pluginId>/ui/*` | Embedded Host SPA assets, SPA GET fallback, and active plugin JS/CSS bundles served by [LazyTuiHub.Web](../../src/LazyTuiHub.Web/). |

This protocol boundary unifies local (`mise run run`, defaulting to `http://127.0.0.1:5170`) and remote HTTPS operation under one Kestrel host. The UI runs identically in any standards-compliant browser or thin WebView container. Worker mode (`--worker=true`) never maps the Web shell or `/api/web/*`.

When `Access:Enabled=true`, [AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs) continues enforcing HTTPS (`403` on plain HTTP) and `Authorization: Bearer <token>` (with optional `X-LazyTuiHub-Account` header and `Cache-Control: no-store`) on every data and control endpoint. Unauthenticated `GET`/`HEAD` access is permitted solely for static Host Shell assets, SPA navigation fallbacks, active plugin static bundles (`/plugins/{pluginId}/ui/*`), and `/api/web/status` (alongside `POST /v1/sessions:authenticateUser` for sign-in). Static bundles contain code only, never workspace data.

## Single-DLL delivery and version cadence

The Host Web Shell (`src/LazyTuiHub.Web/web/dist/**/*`) compiles into `LazyTuiHub.Web.dll` as `EmbeddedResource` entries under `LazyTuiHub.WebShell/*`. Each UI-bearing plugin embeds its own `web/dist/**/*` into its single plugin `.dll` under `LazyTuiHub.WebUi/*` via [LazyTuiHub.Sdk.targets](../../src/LazyTuiHub.Sdk/build/LazyTuiHub.Sdk.targets), which also writes `webEntry` into the embedded `plugin.json` manifest. No separate frontend deployment directory or runtime Node.js process is shipped to users.

`LazyTuiHub.Web` centralizes embedded shell and plugin asset lookup in `WebAssetStore`, serving `/plugins/{pluginId}/ui/*` strictly when `PluginRuntime.IsActive(pluginId)` is true—returning `404` for disabled or absent plugins—and emitting strong SHA-256 `ETag` headers with `304 Not Modified` handling. During frontend development, `LAZYTUIHUB_WEB_DEV_ROOT` can serve host assets from disk without recompiling C#. Build, check, and release rules live in the [Web UI tooling Note](2026-12-12-web-ui-tooling.en.md), and development workflows live in the [Web workspace guide](../../docs/development/web-workspace.en.md).

Because host and plugin bundles compile and ship independently, the host shell and native mount contract follow a conservative, game-engine-style major-version cadence while official plugins iterate rapidly in minor releases without forcing coordinated host rebuilds.

## Native DOM plugin contract and official stack

Host-to-plugin UI integration uses a framework-agnostic native DOM contract defined in the type-only declaration [plugin-contract.d.ts](../../.agents/web/plugin-contract.d.ts) (`@lazytuihub/plugin-contract`): a plugin ESM entry exports `mount(container: HTMLElement, context: PluginMountContext)` returning either a `PluginMountHandle` (`{ unmount(), update?(context) }`) or a cleanup function. `PluginMountContext` exposes a single cohesive surface—metadata (`pluginId`, `pageId`, `locale`, `reducedMotion`, `accessEnabled`, `session`, `activePluginIds`), `signal`, `theme` (`SubscribableValue<ColorScheme>`), `storage`, `navigation`, `shortcuts`, `events`, `api` (`fetch`, `fetchJson`), `notify`, `browseDirectory`, and `setPageBadge`—with stable `context` identity across updates. Each plugin compiles into a self-contained ESM bundle (`dist/index.js` + `dist/style.css`) with zero shared React, Zustand, or query-client runtime across the host-plugin boundary. Future plugins may adopt any Web framework or vanilla DOM without coupling to the host's frontend runtime.

Official bundled Web interfaces (Host Shell, Reader, and Games) standardize on:

- **React 19** with `babel-plugin-react-compiler` for declarative UI and automatic memoization.
- **Adobe Spectrum 2 (`@react-spectrum/s2`)** for desktop-grade accessible components, Light/Dark color schemes, and compile-time atomic style macros (`unplugin-parcel-macros` + `lightningcss`). All bundled code uses Apache-2.0 library assets; `stripAdobeFontsPlugin()` removes the built-in Adobe Clean loader and `@font-face` rules so zero proprietary Adobe Clean fonts are bundled and zero requests reach `use.typekit.net`, relying instead on system and open-source UI/monospace font stacks.
- **`@xyflow/react`** inside the Host Shell for the ComfyUI-style interactive workflow graph editor.
- **`@tanstack/react-query`** for server-state caching, cursor pagination, and stale-request cancellation.
- **`zustand`** for concise, module-scoped UI state.

## Structural anti-collision isolation

Under the [plugin contract](2026-11-17-mvp-plugins.en.md), plugins remain fully trusted in-process extensions rather than untrusted sandboxed tenants. Both C# and Web layers enforce structural anti-collision boundaries so plugins cannot accidentally overwrite each other's state, routes, storage, or shortcuts:

| Layer | Anti-collision mechanism |
| --- | --- |
| C# storage & files | `DaoNames` namespaces SQL tables by plugin ID; `PluginRegistration.PluginDataDirectory` isolates plugin-managed files under `<workspace>/plugins/<pluginId>`; access-controlled resources use `lazytuihub://<pluginId>/...` URIs. |
| C# DI & HTTP | `PluginRuntime.ConfigurePlugin` rejects unkeyed `HttpClient` and `HttpMessageHandler` registrations (requiring a service key while retaining multi-provider plugin interfaces); plugins declare directory-browse permissions via `PluginRegistration.FilesystemBrowsePermissions` so `LazyTuiHub.Web` holds zero hardcoded plugin IDs; plugin routes live under `/api/plugins/<pluginId>/*`; static UI assets serve only from `/plugins/<pluginId>/ui/*` while active via `WebAssetStore`; `IWebEventBroadcaster` envelopes every SSE event with `pluginId`. |
| Web runtime & state | Each plugin runs inside its own self-contained ESM closure and creates a fresh `QueryClient` and session-scoped Zustand store per `mount()`, releasing both on `unmount()`. |
| Web storage, routing & lifecycle | `context.storage` prefixes keys automatically (`lth:${clusterId}:${pluginId}:`) so plugins never touch raw `localStorage`; `context.navigation` scopes sub-routing strictly under `/p/{pluginId}/{pageId}`; `context.signal` (`AbortSignal`) cancels in-flight `context.api` calls automatically on unmount, route switch, or sign-out. |
| Web shortcuts, events & theming | `context.shortcuts` dispatches only while that plugin is the active foreground view and suppresses editable inputs, IME composition, and open host modals; `context.events` filters the host SSE stream strictly by `event.pluginId === pluginId`; each plugin roots its own Spectrum `<Provider elementType="div">` synced from `context.theme` and scopes all custom CSS properties to its plugin root selector rather than `:root`. |

## Implemented scope and verification boundary

- **Host Web Shell (`src/LazyTuiHub.Web/web`)**: Implements the authentication gate (`/api/web/status`, `POST /v1/sessions:authenticateUser`, `POST /v1/sessions:revokeSession`, account header switching), collapsible workstation sidebar with dynamic `DeclaredPage` modules and live `setPageBadge` counts, Nodes & Cluster control plane (`/nodes`), interactive `@xyflow/react` Workflows canvas (`/workflows`, supporting node creation from registered descriptors, DAG auto-layout, editable node settings, missing-plugin diagnostics, saving, and execution), global `Cmd/Ctrl+K` Operations Palette and `/operations` view over `/api/web/capabilities`, controlled host Directory Browser dialog (`context.browseDirectory()` over `/api/web/fs`), and unified Settings (`/settings` covering Appearance Light/Dark + Reduced Motion, Account & URI Grants, lossless Plugins enable/disable/settings/hooks with restart-required notice, and Storage & DAO Retention).
- **Reader plugin (`plugins/LazyTuiHub.Plugin.TuiHub.Articles/web`)**: Consumes Articles Proto JSON routes (`/v1/articles`, `:summarize`, `:markRead`, `:markUnread`) and optional RSS routes (`/v1/feeds`, `:refresh`, `:checkFeedAccess`) when `lazytuihub.plugin.tuihub.rss` is active. Provides a container-responsive 3-pane reading desk, explicit non-auto-read semantics that keep the active article open after marking read in Unread scope, and a browser-native `DOMParser` whitelist HTML sanitizer mounting safe DOM nodes directly without `dangerouslySetInnerHTML`, scripts, styles, iframes, forms, or unsafe URL schemes.
- **Games plugin (`plugins/LazyTuiHub.Plugin.TuiHub.Games/web`)**: Consumes `/api/plugins/lazytuihub.plugin.tuihub.games/*` (including `/overview` with `{ id, name, description }` scanner descriptors and transactional `PATCH /games/{id}/fields` accepting `{ title, categories, fields }`). Provides scope/source navigation, a Sources & Folders canvas view, a 2:3 poster grid (with aligned row geometry and missing-cover placeholders) paired with a Spectrum `TableView`, a stale-async-safe collapsible right Inspector showing installations, online inventory, and per-field provenance with one-click override restore, and all six dialogs (Add Game, Connect Account with masked token and `202 pending` Steam OpenID polling, Scan Local Directory via `context.browseDirectory()`, Identify/Match Catalog, Edit Metadata, and Reassign/Split Observation).

Automated checks cover TypeScript typechecking, Biome linting/formatting, Vite host and plugin bundle invariants (zero `@font-face` or `typekit.net` references and zero unresolved bare imports in plugin ESM), and backend Web/Games integration tests (`tests/LazyTuiHub.Tests/Web/`). Live browser ergonomics, real CJK IME composition, screen-reader announcements, and cross-browser rendering follow the [UI verification guide](../../docs/development/web-ui-review.en.md); build success alone does not certify live browser acceptance.
