# Avalonia desktop MVP

English | [中文](desktop-mvp.zh.md)

The desktop uses Avalonia and [Universal UI](universal-ui.en.md). AppShell owns workspace connection, authentication and unified settings. Activated plugins contribute the business destinations. The [UI decision](../../.agents/notes/2026-12-08-mvp-avalonia-universal-ui.en.md) records the current architecture; [UI review](desktop-ui-review.en.md) distinguishes the delivery requirements from observed verification.

## Start and connect

```sh
mise run run:desktop
mise run run:desktop -- --database /path/to/workspace.db
mise run run:desktop -- --endpoint https://SERVER
```

The default development task opens the connection page without injecting a database path. Local builds and local Release packages open a workspace only after an explicit `--database`, `database` environment setting or file selection. They do not silently create a database under the user's application-data directory. Only CI distributions may use the platform's per-user default. CLI/server commands retain their explicit-path requirements. [Delivery policy](../../.agents/notes/2026-11-24-dotnet-delivery.en.md)

Open or create a local database through the connection page, or enter an HTTPS server and sign in. The window starts before the workspace host is created. Switching workspaces or signing out releases the workspace session, page cache and associated services. Local single-account mode opens directly; access-enabled local workspaces and remote servers use the same explicit authentication flow. Errors keep the connection target and useful input visible. A network interruption preserves loaded content and offers reconnect; session expiry asks the user to authenticate again.

The CLI, server and local desktop can share an explicitly selected database. Adjacent `keys/` protect pagination tokens and provider credentials. Use a separate database for experiments. The distribution supplies `plugins/plugins.json`; `--plugin-directory` selects another deployment. Local desktop services run in-process without a loopback HTTP listener, while remote mode uses the HTTPS client.

## Navigation and settings

The main navigation comes from active, permitted plugin module declarations. Reader supports local and remote workspaces; the current Games module is local. Plugin availability, permission and remote support determine visibility through the same descriptor model. If no business module is available, settings remains accessible so the user can inspect or enable plugins.

The fixed entries are settings and the command palette. Cmd+K on macOS or Ctrl+K elsewhere opens operations; Cmd/Ctrl+, opens settings. macOS menu and sidebar shortcuts follow the actual host, irrespective of the selected design.

Settings groups workspace/account, appearance, plugins, storage/retention, workflows/operations and optional plugin contributions. Plugins may register a settings section; they are not required to move high-frequency business actions out of their module. Games catalog/key diagnostics belong here, while account connection and folder scans stay in Games.

Plugin settings show saved enablement separately from current activation and missing files. Changes require restart; required plugins cannot be disabled. Missing or disabled plugins retain their saved metadata and data under the plugin/storage contracts. Storage cleanup requires the operation's data-loss notice and explicit confirmation. Workflows show definitions, execution plans and non-executable reasons. Operations uses typed parameter models and data templates, supports cancellation/output and refreshes affected modules after writes. It is a developer tool, not the login screen.

## Appearance and layout

Choose Automatic, Fluent, MacOS or Material under settings. Automatic uses the host only to select a default. Save a different design and show a restart-required banner; the running process retains its installed theme and windows. System/Light/Dark and Reduce Motion apply immediately. Appearance failures remain visible rather than silently discarding the preference.

`--desktop-settings` explicitly selects the preference file. Workspace-relative preferences and explicit overrides remain distinct from permission to open a database. The launcher and connection flow own resolving the path; views do not invent developer paths or database defaults.

UniversalUi owns the 600/840/1200-DIP window classes and the four scaffolds. Wide workspaces can show source navigation, collection and inspector; narrower workspaces use fewer inline panes, overlays and a back action. Drawers own their scrim, keyboard containment, busy-close protection and useful focus return. Plugins bind slots and selected state instead of rearranging controls in code-behind. The [component guide](universal-ui.en.md) contains the visual resources and authoring constraints.

## Reader

Reader belongs to Articles. RSS optionally supplies subscription management through `IArticleSources`; removing RSS hides its management actions while saved articles remain readable.

Use the source sidebar and Unread, Today or All articles groups. Source counts and the current read-state scope accompany full-text search. Article rows show source/time, title, clean text excerpt and unread state. Cursor loading appends results; a failed next page can be retried without discarding loaded content. Read state changes explicitly through the action or shortcut, so moving through a list does not consume unread entries. Updating an unread item preserves the active reading view until the user moves or refreshes.

Subscription creation and rename use separate drawer state. Creation is followed by the first fetch; a failed fetch leaves the saved subscription available for retry. Unsubscribe explains that collected articles remain. The reading area projects AngleSharp-parsed HTML into native headings, paragraphs, inline text, quotations, code, lists, links and images. It runs no JavaScript, external CSS, forms or embedded active documents. HTTP/HTTPS links go through the platform service; images use shared `RemoteImage` loading and placeholders.

Find, read/unread, original-link and detail/back shortcuts must respect editor focus and input-method composition. The reader's view models own query, selection and operations; framework scaffolds own responsive presentation.

## Games

Games combines online collections and local installations with source metadata and personal overrides. Prepare official datasets with `mise run setup:datasets`; compilation embeds the selected offline snapshot rather than downloading during a build. [Game library](../../.agents/notes/2026-11-23-mvp-games.en.md) · [Dataset setup](streaming-mvp.en.md)

Use the left navigation for All games, Installed, Online, Needs match and individual sources. Sources & folders changes the main canvas without replacing the whole navigation context. The shelf offers search, category/provider filters, sorting and poster/list views. Posters keep a 2:3 cover area, a fixed two-line title slot and one metadata line, including missing covers and long titles. Shared interactive cards own selection, hover and keyboard focus; the grid supports directional navigation.

The inspector shows installations, online ownership/playtime and field provenance. Add game, Connect account, Scan folder, Identify, Edit information and Reassign entry each use a separate drawer view model. Failed submissions retain their drafts. Personal field overrides can be cleared back to source values; reassignment captures the particular installation or collection record being moved. News subscriptions can navigate to Reader when that module is available.

Use configured provider credentials and official catalog sources. Steam may require the host's shared Web API key or a personal key. Catalog/key diagnostics explain missing prerequisites without displaying secrets. Launching game executables and live process timing are outside this UI increment.

## Plugin authoring and lifecycle

| Area | Owner |
| --- | --- |
| Theme resources, semantic controls, responsive scaffolds and shared image loading | `LazyTuiHub.UniversalUi` |
| Module/settings declarations, view-model support and host service contracts | `LazyTuiHub.Sdk.Avalonia` |
| Connection/session lifecycle, unified settings, platform services and command palette | `LazyTuiHub.Desktop` |
| Business subnavigation, data projection, view models and typed operations | The owning plugin's `Gui/` and frontend layer |

Register modules through `AddDesktopPage` and optional settings through `AddDesktopSettingsSection`. Declarations supply icon/order, remote support and optional read-resource requirements. The host creates and caches a module within the active workspace session, then releases it when that session ends. Server and CLI code stay independent of Avalonia.

Views use parameterless construction, compiled bindings and polymorphic data templates. Inject business services and `RunDesktopOperation` into view models; use host navigation, toast, external-URI, clipboard and file-picker services instead of reaching into a window or visual tree. Closing cancels and drains tracked work without blocking the UI thread; cancellation does not undo committed changes.

## Verify the delivery

```sh
mise -E development run test:desktop
mise -E development run gallery:ui -- --design fluent
mise run check
```

Follow the [UI review guide](desktop-ui-review.en.md) for the component states and connection/Reader/Games journeys. Record the actual OS, backend and design. A prior prototype, gallery smoke or successful build does not establish completion of these journeys, native parity, Android support or legacy Windows GUI support. Independent [framework comparisons](ui-comparison.en.md) remain historical references, not another supported product frontend.
