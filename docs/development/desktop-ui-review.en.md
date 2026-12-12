# Web UI verification guide

English | [中文](desktop-ui-review.zh.md)

Review each Web capability at the abstraction its consumer uses: plugin bundles must honor the native DOM `mount(container, context)` contract cleanly, and delivered workspace journeys must let users finish real tasks across browsers and input methods. [Framework usability](../../.agents/notes/2026-12-07-framework-usability.en.md) · [MVP Web frontend](../../.agents/notes/2026-12-11-mvp-web-frontend.en.md)

## Automated verification

```sh
mise run check:web
mise run build
mise run test
mise run check
```

Automated checks validate:

- **Lint, format, types, and bundles (`check:web`)**: Biome checks `.agents/web`, `src/LazyTuiHub.Web/web/src`, and `plugins/*/web/src`; `tsc --noEmit` verifies all TypeScript sources against `.agents/web/plugin-contract.d.ts`; `build:web` produces `src/LazyTuiHub.Web/web/dist/` and each plugin's `web/dist/{index.js,style.css}`.
- **Bundle hygiene**: Confirm host and plugin outputs contain zero `@font-face` or `use.typekit.net` references, and each plugin `dist/index.js` contains zero unresolved bare module imports and imports cleanly as standalone ESM exporting `{ mount }`.
- **Host embedding and HTTP contracts (`test`)**: `tests/LazyTuiHub.Tests/Web/` verifies embedded Host Shell delivery, active-only `/plugins/{pluginId}/ui/*` serving (`404` when disabled), strong ETag/304 responses, worker-mode Web exclusion, `Access:Enabled=true` HTTPS and Bearer enforcement, `/api/web/*` control-plane endpoints, and `/api/plugins/lazytuihub.plugin.tuihub.games/*` journeys.

Automated passes establish build, type, and API integrity; they do not certify live browser layout, CJK IME composition, or screen-reader ergonomics.

## Live browser product journeys

Start the workspace with `mise run run` (or an `Access:Enabled=true` HTTPS host) and inspect the following journeys in a real browser with DevTools open:

- **Authentication, theme, and shell**: Verify single-account launch and `Access:Enabled=true` HTTPS Sign-In (`/api/web/status` -> `POST /v1/sessions:authenticateUser`), account header switching, expired-session recovery, Sign Out (`POST /v1/sessions:revokeSession`), live SSE indicator, sidebar collapse, live Light/Dark and Reduced Motion switching, and zero requests to `use.typekit.net` in the Network tab.
- **Nodes & Cluster (`/nodes`)**: Verify primary coordinator identity, resources, and operations; verify peer worker cards/table showing online/offline status lights, advertised resources, exported operations, unreachable diagnostics, and manual refresh.
- **Workflows canvas (`/workflows`)**: Verify lazy loading of `@xyflow/react`, adding nodes from registered descriptors, dragging nodes, connecting and deleting typed ports, editing JSON settings (`nodrag nowheel`) without dragging nodes, missing-plugin and unavailable-peer diagnostics, saving definitions, and running execution to inspect outputs.
- **Operations Palette (`Cmd/Ctrl+K` and `/operations`)**: Verify global `Cmd/Ctrl+K` opens the searchable dialog, suppresses plugin shortcuts while open, renders typed parameters (`text`, `number`, `boolean`, `enum`, `secret`) and `dataLossNotice` warnings, masks secrets, and displays `{ ok, result, outputs, notifications }`.
- **Settings (`/settings`)**: Verify Appearance persistence, Account & Grants URI table, Plugins lossless enable/disable with restart-required notice, JSON settings editing, Cleanup/Uninstall confirmation dialogs, and Storage & DAO retention Pause/Resume/Clean actions.
- **Reader (`Articles` + optional `RSS`)**: Verify wide/medium/narrow responsive 3-pane behavior, Unread/Today/All counts synced to the Host sidebar badge, Add/Rename/Refresh/Unsubscribe feed flows (including retaining failed initial fetches with Retry and keeping collected articles on unsubscribe), graceful degradation when RSS is disabled, explicit non-auto-read keeping the open article readable after marking read in Unread scope, sanitized HTML rendering without script/style execution, safe external links, and keyboard shortcuts (`M`, `j`/`k`, `Mod+F`, `Escape`) suppressed during input/IME composition.
- **Games**: Verify scope/origin navigation and `needsMatch` sidebar badge, Sources & Folders actions, 2:3 poster grid row alignment with long titles and missing covers, Spectrum `TableView` right-aligned `tabular-nums` playtime, stale-async-safe right Inspector with per-field provenance and one-click override restore, and all six dialogs (Add Game, Connect Account including masked token and `202 pending` Steam OpenID polling, Scan Local Directory via Host `/api/web/fs` picker, Identify/Match Catalog, Edit Metadata preserving drafts on error, and Reassign/Split Observation).
- **Light/Dark, IME, and accessibility**: Exercise both Light and Dark color schemes, keyboard focus traversal and modal focus containment, real Chinese/Japanese IME composition (Confirm/Enter must not prematurely trigger search or shortcuts), and screen-reader navigation.

Report the actual browser, OS, color scheme, and journeys exercised alongside any failures or partial reruns; never represent a build pass or targeted check as full live acceptance.

## Retired review workflows

The former Avalonia `test:desktop`, `gallery:ui`, `review:desktop` pixel-report workflow, and glyph-center/pixel-noise assertions retired with the Avalonia desktop frontend ([Web UI tooling](../../.agents/notes/2026-12-11-web-ui-tooling.en.md)). Do not reintroduce renderer-coupled pixel scores. Independent [design baselines](../../.agents/prototypes/design-baselines/README.en.md) and [framework comparisons](ui-comparison.en.md) remain optional historical references outside the product solution and default CI.
