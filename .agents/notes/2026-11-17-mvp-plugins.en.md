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
| Required plugins | Host marks `Core` (timer and generic HTTP nodes) as required. Users may disable other bundled plugins. Minimal host diagnostics and saved metadata still start when any plugin—including a required one—is missing. |
| Discovery & manifest | Both bundled (`{AppContext.BaseDirectory}/plugins`) and optional workspace (`<workspace>/plugins`) directories use `manifest.toml` (parsed by `Tomlyn`, supporting quoted `["<id>"]` and unquoted `[<id>]` tables, optional `assembly`, and optional `required`). When `assembly` is omitted, the host performs no directory scanning and resolves the deterministic default filename `<root>/<id>/LazyTuiHub.Plugin.<PascalCase>.dll` (`lazytuihub.plugin.` -> `LazyTuiHub.Plugin.`, each remaining dot-segment split on `-` and PascalCased; custom-cased assemblies declare `assembly`). By default the host merges built-in and optional workspace sources (same-ID workspace plugins override built-in with a startup warning while preserving `Required`; missing `<workspace>/plugins` is silently skipped; broken workspace `manifest.toml` records `DiscoveryError` without blocking built-in plugins). Passing `--plugin-directory <dir>` selects that directory as the sole plugin source. |
| Source & identity | Each plugin ID (`lazytuihub.plugin.<publisher>.<name>`, lowercase ASCII/digits/hyphens) owns one root project under [plugins](../../plugins/) and one entry DLL in `plugins/<id>/`. Default project, assembly, and root namespace use the full dotted PascalCase ID; `PackageId` may vary independently. One instance per ID per host. |

### Entry points, SDK, and 4-quadrant integration

Each root project references [LazyTuiHub.Sdk](../../src/LazyTuiHub.Sdk/)—the standalone bottom-layer contract assembly and single NuGet package (`PackageId=LazyTuiHub.Sdk`, packed via `mise run pack:sdk`, E2E-verified via `mise run verify:sdk`) with **zero** internal `ProjectReference`s (depending solely on `Microsoft.Data.Sqlite` and `Microsoft.AspNetCore.App`). Core plugin-facing contracts—entry points, backend-discriminated storage (`IPluginStorage`, `ISqlitePluginStorage`, interface-reserved `IPostgreSqlPluginStorage` / `IPostgreSqlStorageHelper`), plugin-scoped resource access (`IPluginAccess`, `IResourceAccess`, `SpaceResourceAccess`, `ResourceUri`, `AccessMode`), workflows and shared node helpers (`INodeRegistration`, `INodeContext`, `StreamNodes`, `PacketOperation`, `ExecutionResources`), and capabilities (`[Capability]`, `InteractionOutput`)—live in `LazyTuiHub.Sdk`, while optional SQLite helpers (`PluginSqliteDatabase`, `SqliteSchemaMigrator`, `SqliteKvStore`, `SqliteFtsIndex`, `AddSqliteDatabase`) live in `LazyTuiHub.Sdk.Sqlite` inside the same NuGet package. Each plugin declares `PluginId`, `Title`, optional `PluginVersion`, and `PluginEntryPoint` (`Server`, `Client`; entry types may be `internal` with a public parameterless constructor). The SDK's MSBuild targets (`build/` and `buildTransitive/`) generate and embed `LazyTuiHub.plugin.json` (with `webEntry` when `web/` exists) and `PluginProject.g.cs`, embed `web/dist/**/*` under `LazyTuiHub.WebUi/*`, and feed the distribution index `plugins/manifest.toml`.

| Process mode | Selected entry points |
| --- | --- |
| Server / Web host | `Server` (also serves embedded `LazyTuiHub.WebUi/*` for active plugins) |
| Worker host (`--worker=true`) | `Server` (runs the identical DLL; maps no Web UI) |
| Local CLI | `Server` and `Client` |
| Remote CLI | `Client` |

- **`Server` (`IApplicationPlugin`)**: Registers services, workflow nodes (`INodeRegistration`), code-owned workflows (`PluginRegistration.Workflows` or `StreamWorkflow.Chain`, held in memory per startup), background tasks, optional workspace search providers (`PluginRegistration.Search` mapping `PluginSearchQuery` to space- and URI-ACL-scoped `PluginSearchHit` items carrying canonical `ResourceUri` without letting the host query plugin storage directly), single-direction resource deep-link declarations (`PluginRegistration.ResourceLinks` mapping `lazytuihub://<space>/<pluginKey>/...` URIs to SPA page sub-routes), optional cold-start AuthN/AuthZ SPI providers (`PluginRegistration.AuthProviders` / `PluginRegistration.PermissionProviders`, bound only while active with fail-closed startup validation), Web pages, HTTP endpoints, and directory-browse permissions. Plugins own their own persistence via `PluginRegistration.Storage` and `PluginRegistration.PluginDataDirectory` (no host-managed migrations, retention targets, or `cleanup`/`uninstall` hooks).
- **`Client`**: Registers shared interactive capabilities (`AddCapabilities<T>` / `[Capability]`) and binds local services or remote HTTP clients for CLI use.
- **4-quadrant Web & API integration**:
  - **Plugin Frontend (`/plugins/{pluginId}/*`)**: Declare pages via `PluginRegistration.Pages` (`DeclaredPage(Id, Title, Icon, RequiredReadResource, Order, LocalizedTitles)`). Page ID `"assets"` is reserved and rejected by `PluginRuntime.ValidateContributions` because `/plugins/{pluginId}/assets/*` exclusively serves active-only embedded static bundles (`404` when disabled or missing, never SPA fallback). UI bundles export native DOM `mount(container, context)` with no forced frontend framework.
  - **Plugin Backend API (`/api/plugins/{pluginId}/*`)**: Register routes through `PluginRegistration.MapEndpoints`; `PluginEndpoints` commits buffered `DataSources` to `parent.MapGroup("/api/plugins/{pluginId}")`. Official bundled plugins exposing HTTP APIs (`Rss`, `Articles`, `Calendar`, `Games`, `Gallery`, `Audio`) uniformly use Proto + Google AIP under `/api/plugins/{pluginId}/v1/*`. **Third-party plugins are unrestricted in API format** (REST, RPC, Proto, or custom HTTP) while automatically inheriting `AccessHosting` HTTPS/Bearer auth and active-only `404` lifecycle.
  - **Anti-collision & host permissions**: `PluginRegistration.Storage` (`ISqlitePluginStorage` pointing to `<workspace>/plugin-data/<pluginId>`, or future `IPostgreSqlPluginStorage` pointing to an isolated schema) and `PluginRegistration.PluginDataDirectory` physically isolate plugin data from host `workspace.db` and sibling plugins; `PluginRegistration.Access` (`IPluginAccess`) scopes space and URI ACL checks cleanly; `PluginRegistration.FilesystemBrowsePermissions` authorizes host `/api/v1/filesystem:browse` access without hardcoding plugin IDs in `LazyTuiHub.Web`; `PluginRuntime.ConfigurePlugin` rejects unkeyed `HttpClient` and `HttpMessageHandler` DI registrations (requiring keyed services while permitting multi-provider interfaces); `PluginRuntime.ValidateContributions` enforces that `Pages.RequiredReadResource`, `FilesystemBrowsePermissions`, and `NodeDescriptor.DataAccess` target only the declaring plugin's own prefix; plugin resource URIs are anchored under `lazytuihub://<space>/<pluginKey>/...` and evaluated through `IResourceAccess` ([account identity](2026-11-19-mvp-account-identity.en.md)).

### Plugin relationships and versions

Declare `PluginRelation` (`requires` / `compatibleWith`) and optional NuGet SemVer `PluginVersionRange` (`NuGet.Versioning`, e.g., `[1.0.0,2.0.0)`) on `ProjectReference`, `PackageReference`, `PluginProjectReference`, `PluginReference`, or `PluginAlias`. Multi-domain `compatibleWith` extensions (e.g., `Steam`/`GOG` across Games, Gallery, and Audio; `Bangumi` across Games and Audio) gate optional per-domain registrations via `PluginRegistration.HasPeer(pluginId)` inside `[MethodImpl(MethodImplOptions.NoInlining)]` helper methods so disabling any peer never triggers type loading for that domain. Prefer typed workflow nodes for sharing; direct public-type integrations (e.g., referencing [Games providers](../../plugins/LazyTuiHub.Plugin.TuiHub.Games/Providers/)) own their compatibility.

| A's declaration about B | B absent or disabled | B's version matches | B outside range or missing version |
| --- | --- | --- | --- |
| `requires` | Block A. | Configure B first; activating A requires active B. | Block A and report B, requested range, and installed version. |
| `compatibleWith` | A starts independently. | A may use B when the feature runs; either may start first. | Block A; B follows its own declarations. |

Local composition uses these version ranges; multi-node execution requires every worker's installed plugin IDs and versions to match the primary exactly ([coordination](2026-11-19-mvp-coordination.en.md)).

### Metadata ownership and lossless enablement

- **Exclusive framework metadata ownership**: The framework alone writes host `_sys_plugin_catalog` (saved spec, enablement, settings, JSON declarations) and host `_sys_migrations` in `workspace.db`, while active workflows live in memory as code-owned declarations. Plugins never access `workspace.db` and store their own state exclusively inside their isolated storage target (`<workspace>/plugin-data/<pluginId>` under SQLite). Declarations remain readable as JSON without loading plugin assemblies, preserving provenance (`pluginId`) without auto-deleting or guessing ownership.
- **Separated runtime state**: Saved user enablement, assembly/dependency availability, and current startup activation (`active`, `disabled`, `blocked`, `inactive`, `failed`) are stored separately; missing DLLs never overwrite saved enablement intent.
- **Staged cold startup**: Migrate host `workspace.db` -> load catalog and intent -> discover assemblies -> configure enabled/required plugins in `requires` topological order (plugins initialize/migrate their own storage inside `Configure`, isolating `SchemaCompatibilityException` as `blocked` and runtime failures as `failed`) -> activate plugins in `requires` order -> register nodes, endpoints, and in-memory workflows -> verify task feasibility and start tasks. Registration order never alters cross-plugin feasibility.

| Operation | Behavioral boundary (zero cross-operation dependencies) |
| --- | --- |
| Enable / disable plugin | Updates only `_sys_plugin_catalog.enabled` (applied on next restart; `Required` plugins cannot be disabled). Never touches binaries, plugin data, or other metadata. |
| Binaries & `manifest.toml` | Treated as user/deployment configuration; the host never auto-deletes or mutates plugin DLLs or `manifest.toml`. Removing or restoring DLLs never mutates saved enablement, catalog metadata, or stored plugin data. |
| Remove plugin data (`RemoveData`) | Deletes only the plugin's isolated storage (`<workspace>/plugin-data/<id>` under SQLite; dedicated schema under future PostgreSQL) without requiring the plugin to be enabled, active, or present on disk, and without touching binaries or catalog metadata. |
| Remove plugin metadata (`RemoveMetadata`) | Deletes only the `_sys_plugin_catalog` row without touching binaries or stored plugin data (if the binary remains in `manifest.toml`, the next startup re-observes it cleanly with default state). |

## Key design trade-offs

- **Lossless preservation over Factorio-style pruning**: Missing prototypes never purge stored data or settings; unlike Factorio mods, plugins never mutate global framework declarations directly.
- **Trusted in-process contracts**: Prohibiting plugin writes to framework `_sys_*` metadata is an interface and storage ownership contract, not a security sandbox.
- **No partial activation rollback**: Runtime disposal stops tasks cooperatively via Host/DI cancellation (distinct from data cleanup); plugin initialization side effects have no global rollback guarantee beyond transactional per-plugin schema migrations. Active queues and node state are in-memory and do not survive cold restarts.

## Open and target scope

Verified by multi-process CLI, Web, lifecycle, storage, SDK boundary, and out-of-repo NuGet packaging (`mise run verify:sdk`) tests covering enable/disable/missing/restored cycles, orthogonal data and metadata removal, transactional rollback, per-plugin migration isolation, active-only `/plugins/{id}/assets/*` `404` checks, and reserved `"assets"` page rejection. Remaining scope: host Settings UI interaction design for data/metadata removal, private native dependency packaging, durable runtime-state preservation, and PostgreSQL runtime implementation.
