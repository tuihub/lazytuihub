# Web workspace frontend (`LazyTuiHub.Web`)

English | [中文](web-workspace.zh.md)

LazyTuiHub serves an embedded pure Web frontend directly from the .NET host ([LazyTuiHub.Web](../../src/LazyTuiHub.Web/)). The Host Web Shell owns authentication, cluster/workflow control views, operations discovery, unified settings, and the native DOM plugin loader; activated, permitted plugins supply business modules as embedded self-contained ESM bundles. See the [MVP Web frontend Note](../../.agents/notes/2026-12-11-mvp-web-frontend.en.md) and [Web UI tooling Note](../../.agents/notes/2026-12-12-web-ui-tooling.en.md) for architectural decisions, and the [UI verification guide](web-ui-review.en.md) for review obligations.

## Start, build, and develop

```sh
mise run build:web
mise run build
mise run run
```

`mise run run` starts the Kestrel host with `.local/workspace/workspace.db` and defaults `ASPNETCORE_URLS` to `http://127.0.0.1:5170`; open that URL in any modern browser. Pass `--database /path/to/workspace.db` or `--urls http://127.0.0.1:5080` after `--` to override defaults. Local builds and local Release packages require an explicit `--database` argument or `database` environment variable and never silently open a per-user application-data directory; only CI distribution packages may use the platform per-user default. [Delivery policy](../../.agents/notes/2026-12-12-dotnet-delivery.en.md)

Use `mise run build:web` to rebuild the Host Shell (`src/LazyTuiHub.Web/web`) and all plugin Web bundles (`plugins/*/web`), `mise run check:web` to run Biome linting/formatting and `tsc --noEmit`, and `mise run format:web` (or `mise run format:code`) to format source files. Plain `dotnet build` succeeds without pre-built `web/dist/` for fast C#-only inner loops; `mise run build`, `check:analyzers`, and `mise -E production run release` build Web assets first and enforce `-p:RequireWebAssets=true`. `mise run test` also builds Web assets before running xUnit.

During active Host Shell iteration you can run Vite's dev server against a running host (`LAZYTUIHUB_API_TARGET=http://127.0.0.1:5170` proxies `/api`, `/v1`, and `/plugins`), or set `LAZYTUIHUB_WEB_DEV_ROOT` on the host process to serve rebuilt disk assets without recompiling C#.

```sh
mise exec -- pnpm --filter @lazytuihub/web-host exec vite --config ../../../.agents/web/vite.host.mjs
```

Worker mode (`--worker=true`) runs the exact same host and plugin `.dll` binaries as a headless worker node and never maps the Web shell or `/api/web/*`.

## Authentication and unified local/remote access

Local and remote interactive sessions share the same HTTP/JSON and SSE protocol with zero proprietary WebView JavaScript bridges. Single-account local mode opens the workspace directly. When `Access:Enabled=true`, [AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs) enforces HTTPS (`403` on plain HTTP) and `Authorization: Bearer <token>` (with optional `X-LazyTuiHub-Account` header and `Cache-Control: no-store`) on every `/v1/*`, `/lazytuihub.*`, and `/api/*` endpoint.

Unauthenticated `GET`/`HEAD` requests are allowed solely for `/api/web/status`, static Host Shell assets (`/`, `/assets/*`, SPA navigation fallback), and active plugin static bundles (`/plugins/{pluginId}/ui/*`, returning `404` for disabled or absent plugins), alongside `POST /v1/sessions:authenticateUser` for sign-in. The Host Shell probes `/api/web/status`, displays the Spectrum 2 Sign-In screen when required, switches accounts via `X-LazyTuiHub-Account`, and revokes sessions via `POST /v1/sessions:revokeSession`. `WebAssetStore` serves embedded shell and active plugin bundles with strong SHA-256 `ETag` headers and `304 Not Modified` support.

## Host Shell and control plane

- **Workspace sidebar**: Dynamically populates **Modules** from `GET /api/web/bootstrap` (`accessEnabled`, `session`, `activePluginIds`, `pages`, `cluster` — `DeclaredPage` entries sorted by `order`, filtered by plugin activation and `RequiredReadResource`), showing live badge counts updated through `context.setPageBadge(count)`, alongside **System** entries, cluster ID, live SSE indicator (`/api/web/events`), and a quick Light/Dark toggle.
- **Nodes & Cluster (`/nodes`)**: Consumes `GET /api/web/nodes` to inspect the primary coordinator's advertised resources and operations plus every configured peer worker's live reachability, resources, exported operations, and error diagnostics.
- **Workflows (`/workflows`)**: Lazy-loads an interactive `@xyflow/react` canvas over `GET/PUT /api/web/workflows` and `POST /api/web/workflows/{name}/execute`. Supports adding registered nodes, connecting/deleting typed ports, editing node JSON settings (`nodrag nowheel`), DAG auto-layout, inspecting missing-plugin or unavailable-peer diagnostics, saving definitions, and viewing execution outputs.
- **Operations (`Cmd/Ctrl+K` and `/operations`)**: Searches `GET /api/web/capabilities` (derived from `[Capability]` methods shared with the CLI), renders typed forms (`text`, `number`, `boolean`, `enum`, `secret`) with `dataLossNotice` warnings, and executes `POST /api/web/capabilities/{group}/{action}`.
- **Settings (`/settings`)**: Groups **Appearance** (live Light/Dark and Reduced Motion), **Account & Grants** (session details, URI grants table, account switching, Sign Out), **Plugins** (`GET /api/web/plugins`, lossless enable/disable with restart-required notice, opaque JSON settings editor, explicit Cleanup/Uninstall hooks with confirmation), and **Storage & DAO** (`GET /api/web/dao`, providers, requirements/offers, and delegated retention Pause/Resume/Clean actions).

## Bundled plugin modules

### Reader (`lazytuihub.plugin.tuihub.articles`)

Reader lives in `plugins/LazyTuiHub.Plugin.TuiHub.Articles/web` and consumes Articles Proto JSON routes (`/v1/articles`, `/v1/articles:summarize`, `:markRead`, `:markUnread`) plus RSS routes (`/v1/feeds`, `:refresh`, `:checkFeedAccess`) when `lazytuihub.plugin.tuihub.rss` is listed in `context.activePluginIds`. Disabling RSS hides subscription management cleanly while saved articles remain readable.

The module implements a container-measured 3-pane reading desk (wide/medium/narrow), smart views (Unread, Today, All articles) pushing total unread count to the Host sidebar badge, server-side search and cursor pagination, and explicit non-auto-read semantics that keep an open article readable after marking it read in Unread scope. Article HTML passes through a browser-native `DOMParser` whitelist sanitizer that mounts safe DOM nodes directly (zero `dangerouslySetInnerHTML`, no scripts, inline styles, iframes, forms, or unsafe URL schemes).

### Games (`lazytuihub.plugin.tuihub.games`)

Games lives in `plugins/LazyTuiHub.Plugin.TuiHub.Games/web` and consumes `/api/plugins/lazytuihub.plugin.tuihub.games/*` (including `/overview` returning `{ id, name, description }` scanner descriptors and transactional `PATCH /games/{id}/fields` accepting `{ title, categories, fields }`). Prepare official offline detection and cross-ID datasets with `mise run setup:datasets` before building. [Game library Note](../../.agents/notes/2026-11-23-mvp-games.en.md)

The module provides scope/origin navigation (pushing `needsMatch` to the Host badge), a **Sources & Folders** canvas view (account sync, follow game news when RSS is active, disconnect keeping snapshot, folder re-scan/remove, offline SQLite catalog status), a responsive 2:3 poster grid (aligned rows with missing-cover fallback) paired with a Spectrum 2 `TableView`, and a stale-async-safe collapsible right Inspector showing installations, online holdings, and per-field provenance with override restore. Six dedicated dialogs cover Add Game, Connect Account (masked personal token and `202 pending` Steam OpenID polling), Scan Local Directory (using the host's `/api/web/fs` picker via `context.browseDirectory()`), Identify/Match Catalog, Edit Metadata, and Reassign/Split Observation.

## Authoring plugin Web modules

| Area | Owner |
| --- | --- |
| Centralized Vite, Biome, TypeScript config and `PluginMountContext` types | `.agents/web/`, root `biome.json`, `tsconfig.json`, `pnpm-workspace.yaml` |
| Static asset delivery (`WebAssetStore`), ETag/304, auth boundary, SSE and `/api/web/*` | `src/LazyTuiHub.Web/` and `src/LazyTuiHub/Access/AccessHosting.cs` |
| Plugin manifest `webEntry`, `LazyTuiHub.WebUi/*` embedding and `RequireWebAssets` gate | `src/LazyTuiHub.Sdk/build/LazyTuiHub.Sdk.targets` |
| Standalone plugin ESM bundle and plugin HTTP routes | `plugins/<PluginProject>/web/` and `PluginRegistration.MapEndpoints` |

To add a Web UI to a plugin:

1. Register a page in the plugin's `Server` entry via `registration.Pages.Add(new DeclaredPage(id, title, icon, requiredReadResource, order))`, map plugin-specific endpoints under `/api/plugins/<pluginId>/*` via `registration.MapEndpoints`, and add any controlled directory-browse grants to `registration.FilesystemBrowsePermissions` (so `LazyTuiHub.Web` never hardcodes plugin IDs). Keep plugin-managed files under `registration.PluginDataDirectory` and register any `HttpClient` or `HttpMessageHandler` as a keyed service (unkeyed BCL transport registrations are rejected by `PluginRuntime`).
2. Add a minimal `web/package.json` and `web/src/index.tsx` (no per-plugin `vite.config` or `tsconfig`) exporting `mount(container: HTMLElement, context: PluginMountContext)` matching [@lazytuihub/plugin-contract](../../.agents/web/plugin-contract.d.ts). Official bundled plugins use React 19 + `@react-spectrum/s2` + `@tanstack/react-query` + `zustand`, while third-party plugins may use any Web framework or vanilla DOM.
3. Respect structural anti-collision rules: create fresh per-mount `QueryClient` and state stores and dispose them in `unmount()`; treat `context` as a stable object across `update()`; persist preferences only via `context.storage` (never raw `localStorage`); route through `context.navigation`; call APIs through `context.api` (`fetch`/`fetchJson`, wired to `context.signal`); register shortcuts only via `context.shortcuts.register`; consume scoped SSE via `context.events`; root Spectrum `<Provider elementType="div">` inside `container` synced from `context.theme`; and scope custom CSS properties to your plugin root selector rather than `:root`.
4. Never bundle proprietary `Adobe Clean` fonts or external font CDNs; `stripAdobeFontsPlugin()` in `.agents/web/vite.shared.mjs` enforces system and open-source font stacks.

## Verify the delivery

```sh
mise run check:web
mise run test
mise run check
```

Follow the [UI verification guide](web-ui-review.en.md) for live browser journeys, CJK IME, Light/Dark, and accessibility checks.
