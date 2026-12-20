---
status: proposed
category: architecture
---
# MVP trusted plugins and lossless enablement

English | [中文](2026-11-17-mvp-plugins.zh.md)

## Effective contract and boundaries

This Note defines trusted cold-start plugin composition, manifest ownership, 4-quadrant Web/API integration, and lossless enablement across [framework](2026-11-17-mvp-framework.en.md), [node execution](2026-11-17-mvp-node-execution.en.md), [storage and DAO](2026-11-17-mvp-storage-dao.en.md), [API transport and routing](2026-12-19-api-transport-and-routing.en.md), and [Web frontend](2026-12-11-mvp-web-frontend.en.md).

### Execution model and packaging

| Boundary | Contract |
| --- | --- |
| Execution & trust | Host and plugins share one process via direct C# calls and the default `AssemblyLoadContext` (plus `AssemblyDependencyResolver` for private managed dependencies). Plugins are fully trusted; no in-process sandbox, runtime unload, or hot reload is promised. |
| Lifecycle | Cold-start loading only. Enablement, settings, and assembly updates take effect after restart. |
| Required plugins | Host marks `Core` (timer and generic HTTP nodes) as required; workspace SQLite DAO, migrations, and retention are built into the host/framework. Users may disable other bundled plugins. Minimal host diagnostics and saved metadata still start when any plugin—including a required one—is missing. |
| Discovery & manifest | Both bundled (`{AppContext.BaseDirectory}/plugins`) and optional workspace (`<workspace>/plugins`) directories use `manifest.toml` (parsed by `Tomlyn`, supporting quoted `["<id>"]` and unquoted `[<id>]` tables, optional `assembly`, and optional `required`). When `assembly` is omitted, the host performs no directory scanning and resolves the deterministic default filename `<root>/<id>/LazyTuiHub.Plugin.<PascalCase>.dll` (`lazytuihub.plugin.` -> `LazyTuiHub.Plugin.`, each remaining dot-segment split on `-` and PascalCased; custom-cased assemblies declare `assembly`). By default the host merges built-in and optional workspace sources (same-ID workspace plugins override built-in with a startup warning while preserving `Required`; missing `<workspace>/plugins` is silently skipped; broken workspace `manifest.toml` records `DiscoveryError` without blocking built-in plugins). Passing `--plugin-directory <dir>` selects that directory as the sole plugin source. |
| Source & identity | Each plugin ID (`lazytuihub.plugin.<publisher>.<name>`, lowercase ASCII/digits/hyphens) owns one root project under [plugins](../../plugins/) and one entry DLL in `plugins/<id>/`. Default project, assembly, and root namespace use the full dotted PascalCase ID; `PackageId` may vary independently. One instance per ID per host. |

### Entry points, SDK, and 4-quadrant integration

Each root project references [LazyTuiHub.Sdk](../../src/LazyTuiHub.Sdk/)—the standalone bottom-layer contract assembly and NuGet package (`PackageId=LazyTuiHub.Sdk`, packed via `mise run pack:sdk`, E2E-verified via `mise run verify:sdk`) with **zero** internal `ProjectReference`s (depending solely on `Microsoft.Data.Sqlite` and `Microsoft.AspNetCore.App`). All plugin-facing contracts—entry points, storage (`IPluginStorage`, `IPluginDb`, `IUserKvStore`, `IPluginKvStore`, `ISqliteFtsIndex`), resource access (`IResourceAccess`, `SpaceResourceAccess`, `ResourceUri`, `AccessMode`), workflows and shared node helpers (formerly `LazyTuiHub.Nodes`, now folded into `Sdk`: `INodeRegistration`, `INodeContext`, `StreamNodes`, `PacketOperation`, `ExecutionResources`), and capabilities (`[Capability]`, `InteractionOutput`)—share the unified `LazyTuiHub.Sdk` namespace so external plugins compile with a single `using LazyTuiHub.Sdk;`. Each plugin declares `PluginId`, `Title`, optional `PluginVersion`, and `PluginEntryPoint` (`Server`, `Client`; entry types may be `internal` with a public parameterless constructor). The SDK's MSBuild targets (`build/` and `buildTransitive/`) generate and embed `LazyTuiHub.plugin.json` (with `webEntry` when `web/` exists) and `PluginProject.g.cs`, embed `web/dist/**/*` under `LazyTuiHub.WebUi/*`, and feed the distribution index `plugins/manifest.toml`.

| Process mode | Selected entry points |
| --- | --- |
| Server / Web host | `Server` (also serves embedded `LazyTuiHub.WebUi/*` for active plugins) |
| Worker host (`--worker=true`) | `Server` (runs the identical DLL; maps no Web UI) |
| Local CLI | `Server` and `Client` |
| Remote CLI | `Client` |

- **`Server` (`IApplicationPlugin`)**: Registers services, workflow nodes (`INodeRegistration`), code-owned workflows (`PluginRegistration.Workflows` or `StreamWorkflow.Chain`, held in memory per startup), schema migrations (`Migrations` / `RepeatableMigrations`), explicit KV retention targets (`Retentions`), background tasks, optional `cleanup`/`uninstall` hooks, optional workspace search providers (`PluginRegistration.Search` mapping `PluginSearchQuery` to space- and URI-ACL-scoped `PluginSearchHit` items carrying canonical `ResourceUri` without letting the host query plugin tables directly), single-direction resource deep-link declarations (`PluginRegistration.ResourceLinks` mapping `lazytuihub://<space>/<pluginKey>/...` URIs to SPA page sub-routes), optional cold-start AuthN/AuthZ SPI providers (`PluginRegistration.AuthProviders` / `PluginRegistration.PermissionProviders`, bound only while active with fail-closed startup validation), Web pages, HTTP endpoints, and directory-browse permissions.
- **`Client`**: Registers shared interactive capabilities (`AddCapabilities<T>` / `[Capability]`) and binds local services or remote HTTP clients for CLI use.
- **4-quadrant Web & API integration**:
  - **Plugin Frontend (`/plugins/{pluginId}/*`)**: Declare pages via `PluginRegistration.Pages` (`DeclaredPage(Id, Title, Icon, RequiredReadResource, Order, LocalizedTitles)`). Page ID `"assets"` is reserved and rejected by `PluginRuntime.ValidateContributions` because `/plugins/{pluginId}/assets/*` exclusively serves active-only embedded static bundles (`404` when disabled or missing, never SPA fallback). UI bundles export native DOM `mount(container, context)` with no forced frontend framework.
  - **Plugin Backend API (`/api/plugins/{pluginId}/*`)**: Register routes through `PluginRegistration.MapEndpoints`; `PluginEndpoints` commits buffered `DataSources` to `parent.MapGroup("/api/plugins/{pluginId}")`. Official bundled plugins exposing HTTP APIs (`Rss`, `Articles`, `Calendar`, `Games`, `Gallery`, `Audio`) uniformly use Proto + Google AIP under `/api/plugins/{pluginId}/v1/*`. **Third-party plugins are unrestricted in API format** (REST, RPC, Proto, or custom HTTP) while automatically inheriting `AccessHosting` HTTPS/Bearer auth and active-only `404` lifecycle.
  - **Anti-collision & host permissions**: `PluginRegistration.Storage` (`IPluginStorage` exposing `IPluginDb` / `IUserKvStore` / `IPluginKvStore` and `ISqliteFtsIndex`) scopes tables under readable `p_<publisher>_<name>__*` prefixes and `_sys_kv` rows under `pluginId`; `PluginRegistration.PluginDataDirectory` isolates plugin files under `<workspace>/plugin-data/<pluginId>`; `PluginRegistration.FilesystemBrowsePermissions` authorizes host `/api/v1/filesystem:browse` access without hardcoding plugin IDs in `LazyTuiHub.Web`; `PluginRuntime.ConfigurePlugin` rejects unkeyed `HttpClient` and `HttpMessageHandler` DI registrations (requiring keyed services while permitting multi-provider interfaces); `PluginRuntime.ValidateContributions` enforces that `Pages.RequiredReadResource`, `FilesystemBrowsePermissions`, and `NodeDescriptor.DataAccess` target only the declaring plugin's own prefix; plugin resource URIs are anchored under `lazytuihub://<space>/<pluginKey>/...` and evaluated through `IResourceAccess` ([account identity](2026-11-19-mvp-account-identity.en.md)).

### Plugin relationships and versions

Declare `PluginRelation` (`requires` / `compatibleWith`) and optional NuGet SemVer `PluginVersionRange` (`NuGet.Versioning`, e.g., `[1.0.0,2.0.0)`) on `ProjectReference`, `PackageReference`, `PluginProjectReference`, `PluginReference`, or `PluginAlias`. Multi-domain `compatibleWith` extensions (e.g., `Steam`/`GOG` across Games, Gallery, and Audio; `Bangumi` across Games and Audio) gate optional per-domain registrations via `PluginRegistration.HasPeer(pluginId)` inside `[MethodImpl(MethodImplOptions.NoInlining)]` helper methods so disabling any peer never triggers type loading for that domain. Prefer typed workflow nodes for sharing; direct public-type integrations (e.g., referencing [Games providers](../../plugins/LazyTuiHub.Plugin.TuiHub.Games/Providers/)) own their compatibility.

| A's declaration about B | B absent or disabled | B's version matches | B outside range or missing version |
| --- | --- | --- | --- |
| `requires` | Block A. | Configure B first; activating A requires active B. | Block A and report B, requested range, and installed version. |
| `compatibleWith` | A starts independently. | A may use B when the feature runs; either may start first. | Block A; B follows its own declarations. |

Local composition uses these version ranges; multi-node execution requires every worker's installed plugin IDs and versions to match the primary exactly ([coordination](2026-11-19-mvp-coordination.en.md)).

### Metadata ownership and lossless enablement

- **Exclusive framework metadata ownership**: The framework alone writes plugin catalog, node/page/command/task declarations, migration ledgers (`_sys_migrations`), and retention metadata (`_sys_retention`) in `workspace.db`, while active workflows live in memory as code-owned declarations. Plugins write their own `p_<publisher>_<name>__*` domain tables and `_sys_kv` collections via `PluginRegistration.Storage`. Declarations remain readable as JSON without loading plugin assemblies, preserving provenance (`pluginId`) without auto-deleting or guessing ownership.
- **Separated runtime state**: Saved user enablement, assembly/dependency availability, and current startup activation (`active`, `disabled`, `blocked`, `maintenance`, `inactive`, `failed`) are stored separately; missing DLLs never overwrite saved enablement intent.
- **Staged cold startup**: Migrate host track -> load catalog and intent -> discover assemblies -> stage DI services ordered by `requires` -> pre-migrate backup if any track has pending steps -> activate plugins in `requires` order (running each plugin's transactional `_sys_migrations` track, isolating migration failures/downgrades to that plugin alone) -> register nodes, endpoints, and in-memory workflows -> verify task feasibility and start tasks. Registration order never alters cross-plugin feasibility.

| Operation | Behavioral boundary |
| --- | --- |
| Disable / missing at startup | Hide capabilities, routes, pages, workflows, and assets (`404`); stop tasks; retain all business data, migration tracks, metadata, and settings. Never run `cleanup` or `uninstall`. |
| Re-enable / restored DLL | Run any skipped `_sys_migrations` steps and rebind existing identities, settings, and data without duplicating default tasks or overwriting user edits. |
| Explicit `cleanup` / `uninstall` | Invoked only via `--command plugins` or Host Settings (`ControlService.InvokePluginHook`) with user confirmation. Custom C# `cleanup`/`uninstall` hooks on disabled targets run via CLI cold-start maintenance mode (loading only for hooks with no nodes, routes, commands, or tasks). On `uninstall`, after running any optional plugin hook, the host deterministically purges the plugin's `p_<publisher>_<name>__*` tables/views, `_sys_kv`, `_sys_receipts`, `_sys_retention`, and `_sys_migrations` rows directly from CLI or Web Settings even when disabled or when the plugin DLL is absent. `uninstall` does not delete DLLs or catalog rows yet. |
| Explicit retention | Explicit `PluginRegistration.Retentions` authorizes periodic expiry on `_sys_kv` collections independently of enablement; disabled/missing owners still expire under the host's built-in cleaner. |

## Key design trade-offs

- **Lossless preservation over Factorio-style pruning**: Missing prototypes never purge stored data or settings; unlike Factorio mods, plugins never mutate global framework declarations directly.
- **Trusted in-process contracts**: Prohibiting plugin writes to framework `_sys_*` metadata is an interface and storage ownership contract, not a security sandbox.
- **No partial activation rollback**: Runtime disposal stops tasks cooperatively via Host/DI cancellation (distinct from data cleanup); plugin initialization side effects have no global rollback guarantee beyond transactional per-plugin schema migrations. Active queues and node state are in-memory and do not survive cold restarts.

## Open and target scope

Verified by multi-process CLI, Web, lifecycle, storage, SDK boundary, and out-of-repo NuGet packaging (`mise run verify:sdk`) tests covering enable/disable/missing/restored cycles, maintenance hooks, transactional rollback, per-plugin migration isolation, active-only `/plugins/{id}/assets/*` `404` checks, and reserved `"assets"` page rejection. Remaining scope: initialization failure cleanup, private native dependency packaging, durable runtime-state preservation, richer hook progress/outcomes, and code deletion on uninstall.
