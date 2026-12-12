---
status: proposed
category: architecture
---
# MVP trusted plugins and lossless enablement

English | [中文](2026-11-17-mvp-plugins.zh.md)

## Effective contract and boundaries

This Note defines trusted cold-start plugin composition, manifest ownership, 4-quadrant Web/API integration, and lossless enablement across [framework](2026-11-17-mvp-framework.en.md), [node execution](2026-11-17-mvp-node-execution.en.md), [storage and DAO](2026-11-17-mvp-storage-dao.en.md), [API transport and routing](2026-12-12-api-transport-and-routing.en.md), and [Web frontend](2026-12-11-mvp-web-frontend.en.md).

### Execution model and packaging

| Boundary | Contract |
| --- | --- |
| Execution & trust | Host and plugins share one process via direct C# calls and the default `AssemblyLoadContext` (plus `AssemblyDependencyResolver` for private managed dependencies). Plugins are fully trusted; no in-process sandbox, runtime unload, or hot reload is promised. |
| Lifecycle | Cold-start loading only. Enablement, settings, and assembly updates take effect after restart. |
| Required plugins | Host marks `Core` (greeting, timer, HTTP nodes) and `Storage.Sqlite` (workspace DAO tools) as required; users may disable other bundled plugins. Minimal host diagnostics and saved metadata still start when any plugin—including a required one—is missing. |
| Source & identity | Each plugin ID (`lazytuihub.plugin.<publisher>.<name>`, lowercase ASCII/digits/hyphens) owns one root project under [plugins](../../plugins/) and one entry DLL in `plugins/<id>/`. Default project, assembly, and root namespace use the full dotted PascalCase ID; `PackageId` may vary independently. One instance per ID per host. |

### Entry points, SDK, and 4-quadrant integration

Each root project references [LazyTuiHub.Sdk](../../src/LazyTuiHub.Sdk/) and declares `PluginId`, `Title`, optional `PluginVersion`, and `PluginEntryPoint` (`Server`, `Client`; entry types may be `internal` with a public parameterless constructor). The SDK generates and embeds `LazyTuiHub.plugin.json` (with `webEntry` when `web/` exists), embeds `web/dist/**/*` under `LazyTuiHub.WebUi/*`, and feeds the distribution index `plugins/plugins.json`.

| Process mode | Selected entry points |
| --- | --- |
| Server / Web host | `Server` (also serves embedded `LazyTuiHub.WebUi/*` for active plugins) |
| Worker host (`--worker=true`) | `Server` (runs the identical DLL; maps no Web UI) |
| Local CLI | `Server` and `Client` |
| Remote CLI | `Client` |

- **`Server` (`IApplicationPlugin`)**: Registers services, workflow nodes (`NodeRegistration`), default workflows (`PluginRegistration.Workflows` or `StreamWorkflow.Chain`, insert-if-absent), DAO requirements/offers/retentions, background tasks, optional `cleanup`/`uninstall` hooks, Web pages, HTTP endpoints, and directory-browse permissions.
- **`Client`**: Registers shared interactive capabilities (`AddCapabilities<T>` / `[Capability]`) and binds local services or remote HTTP clients for CLI use.
- **4-quadrant Web & API integration**:
  - **Plugin Frontend (`/plugins/{pluginId}/*`)**: Declare pages via `PluginRegistration.Pages` (`DeclaredPage(Id, Title, Icon, RequiredReadResource, Order, LocalizedTitles)`). Page ID `"assets"` is reserved and rejected by `PluginRuntime.ValidateContributions` because `/plugins/{pluginId}/assets/*` exclusively serves active-only embedded static bundles (`404` when disabled or missing, never SPA fallback). UI bundles export native DOM `mount(container, context)` with no forced frontend framework.
  - **Plugin Backend API (`/api/plugins/{pluginId}/*`)**: Register routes through `PluginRegistration.MapEndpoints`; `PluginEndpoints` commits buffered `DataSources` to `parent.MapGroup("/api/plugins/{pluginId}")`. Official bundled plugins (`Core`, `Rss`, `Articles`, `Games`) uniformly use Proto + Google AIP under `/api/plugins/{pluginId}/v1/*`. **Third-party plugins are unrestricted in API format** (REST, RPC, Proto, or custom HTTP) while automatically inheriting `AccessHosting` HTTPS/Bearer auth and active-only `404` lifecycle.
  - **Anti-collision & host permissions**: `PluginRegistration.PluginDataDirectory` isolates plugin files under `<workspace>/plugins/<pluginId>`; `PluginRegistration.FilesystemBrowsePermissions` authorizes host `/api/v1/filesystem:browse` access without hardcoding plugin IDs in `LazyTuiHub.Web`; `PluginRuntime.ConfigurePlugin` rejects unkeyed `HttpClient` and `HttpMessageHandler` DI registrations (requiring keyed services while permitting multi-provider interfaces); plugin resource URIs are anchored under `lazytuihub://<pluginId>/...` ([account identity](2026-11-19-mvp-account-identity.en.md)).

### Plugin relationships and versions

Declare `PluginRelation` (`requires` / `compatibleWith`) and optional NuGet SemVer `PluginVersionRange` (`NuGet.Versioning`, e.g., `[1.0.0,2.0.0)`) on `ProjectReference`, `PackageReference`, `PluginProjectReference`, `PluginReference`, or `PluginAlias`. Prefer typed workflow nodes for sharing; direct public-type integrations (e.g., Steam/Bangumi/VNDB referencing [Games providers](../../plugins/LazyTuiHub.Plugin.TuiHub.Games/Providers/)) own their compatibility.

| A's declaration about B | B absent or disabled | B's version matches | B outside range or missing version |
| --- | --- | --- | --- |
| `requires` | Block A. | Configure B first; activating A requires active B. | Block A and report B, requested range, and installed version. |
| `compatibleWith` | A starts independently. | A may use B when the feature runs; either may start first. | Block A; B follows its own declarations. |

Local composition uses these version ranges; multi-node execution requires every worker's installed plugin IDs and versions to match the primary exactly ([coordination](2026-11-19-mvp-coordination.en.md)).

### Metadata ownership and lossless enablement

- **Exclusive framework metadata ownership**: The framework alone writes plugin catalog, node/page/command/task declarations, workflows, and data relationships in SQLite. Plugins write their own business tables and return `BusinessChange` through `BusinessStorage`, committing business data and framework metadata atomically in one transaction. Declarations remain readable as JSON without loading plugin assemblies, preserving missing-node parameters and provenance (`pluginId`) without auto-deleting or guessing ownership.
- **Separated runtime state**: Saved user enablement, assembly/dependency availability, and current startup activation (`active`, `disabled`, `blocked`, `maintenance`, `inactive`, `failed`) are stored separately; missing DLLs never overwrite saved enablement intent.
- **Staged cold startup**: Load catalog and intent -> discover assemblies -> stage DI services ordered by `requires` -> stage nodes/endpoints/DAO offers -> resolve required plugins and DAO bindings -> save default workflows -> verify task feasibility and start tasks. Registration order never alters cross-plugin feasibility.

| Operation | Behavioral boundary |
| --- | --- |
| Disable / missing at startup | Hide capabilities, routes, pages, and assets (`404`); stop tasks; retain all business data, metadata, settings, workflows, and relationships. Never run `cleanup` or `uninstall`. |
| Re-enable / restored DLL | Rebind existing identities, settings, and data without duplicating default tasks or overwriting user edits. |
| Explicit `cleanup` / `uninstall` | Invoked only via `--command plugins` or Host Settings (`ControlService.InvokePluginHook`) with user confirmation. Disabled targets may load in maintenance mode for hooks only (no nodes, routes, commands, or tasks). Framework reports completion/error/cancellation without scanning storage to verify semantic cleanup. `uninstall` does not delete DLLs or catalog rows yet. |
| Delegated retention | Explicit `PluginRegistration.Retentions` authorizes scheduled expiry independently of enablement; disabled/missing owners still expire when the storage provider stays active, and missing providers preserve data with `unavailable` diagnostics. |

## Key design trade-offs

- **Lossless preservation over Factorio-style pruning**: Missing prototypes never purge stored references or graphs; unlike Factorio mods, plugins never mutate global framework declarations directly.
- **Trusted in-process contracts**: Prohibiting plugin writes to framework metadata is an interface and storage ownership contract, not a security sandbox.
- **No partial activation rollback**: Runtime disposal stops tasks cooperatively via Host/DI cancellation (distinct from data cleanup); plugin initialization side effects have no global rollback guarantee. Active queues and node state are in-memory and do not survive cold restarts.

## Open and target scope

Verified by multi-process CLI, Web, lifecycle, and storage tests covering enable/disable/missing/restored cycles, cold maintenance hooks, rollback, missing DAO providers, active-only `/plugins/{id}/assets/*` `404` checks, and reserved `"assets"` page rejection. Remaining scope: initialization failure cleanup, private native dependency packaging, durable runtime-state preservation, richer hook progress/outcomes, code deletion on uninstall, and making RSS service calls optional to workflows.
