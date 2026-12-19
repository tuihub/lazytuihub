---
title: Lifecycle & Isolation Boundaries
description: Understand cold-start assembly stages, dependency version rules, lossless enable/disable semantics, and the space and lazytuihub:// isolation model.
sidebar_position: 2
---

During cold start, the host discovers plugins, resolves dependency ranges, runs transactional migrations, and activates features. A validation or migration failure in any non-required plugin isolates only that plugin (`blocked` or `failed`) without taking down the workspace.

## Cold-Start Pipeline

```mermaid
flowchart TD
    S1["Migrate Host Track"] --> S2["Read Catalog & User Intent"]
    S2 --> S3["Discover Assemblies & Validate Manifests"]
    S3 --> S4["Topological Sort by Requires & Collect DI"]
    S4 --> S5{"Pending Plugin Migrations?"}
    S5 -- Yes --> S6["Create Pre-Upgrade Hot Backup"]
    S5 -- No --> S7["Activate Plugins & Run Per-Plugin Migrations"]
    S6 --> S7
    S7 --> S8["Mount Endpoints, Pages, Workflows & Start Tasks"]
```

The host stores **user enable/disable intent**, **assembly presence**, and **current-boot state** (`active`, `disabled`, `blocked`, `failed`, `maintenance`, `inactive`) separately—temporarily removing a DLL never overwrites saved user intent.

## Dependency Relations & Version Matrix

Plugins declare peer dependencies with `Requires` or `CompatibleWith` plus an optional NuGet SemVer `PluginVersionRange` (see [Peer Plugin Collaboration](../building-plugins/peer-plugins.md) for `.csproj` syntax):

| Plugin A's Relation to B | B Missing or Disabled | B Active & In Range | B Out of Range or Unversioned |
| --- | --- | --- | --- |
| **`Requires`** | Blocks A (`blocked`) | Configures B before A | Blocks A and reports version mismatch |
| **`CompatibleWith`** | A activates standalone | Collaborates at runtime; load order unconstrained | Blocks A (prevents silent ABI mismatch); B runs normally |

In multi-node clusters, every worker node must install the exact same plugin IDs and versions as the primary host.

## Lossless Enable/Disable & Explicit Destruction

LazyTuiHub strictly separates hiding features from deleting user data:

| Operation | Guarantees |
| --- | --- |
| **Disable / Missing DLL** | Hides pages, CLI actions, and workflows, returns `404` for routes/assets, and stops tasks; **preserves** all tables, KV records, migration ledgers, and files without running hooks. |
| **Re-enable / Restore DLL** | Applies any skipped migrations automatically and rebinds existing data and settings. |
| **Explicit `Cleanup`** | Runs `registration.Hooks.Cleanup` only on user confirmation (for regenerable caches or disk exports); leaves database tables intact. |
| **Explicit `Uninstall`** | Runs optional `registration.Hooks.Uninstall`, then deterministically drops all plugin-prefixed tables/views and system ledger rows (even if disabled or DLL is absent; DLL files on disk are not deleted). |

> **Note**: Custom C# hooks on a disabled plugin run via local CLI maintenance mode (loads hooks only, without activating features). Collections registered in `registration.Retentions` continue expiring on TTL even while a plugin is disabled.

## Identity, Data Spaces & `lazytuihub://` URIs

All isolation rules anchor on three conventions:

- **Plugin ID**: Lowercase dot-separated `lazytuihub.plugin.<publisher>.<name>`; stripping `"lazytuihub.plugin."` yields `<pluginKey>` (for example `acme.bookmarks`). Use the SDK-generated `PluginProject.Id` constant rather than hardcoded strings.
- **Data Space**: Multi-tenant isolation boundary within a workspace (default `"local"`; `1..63` lowercase ASCII DNS labels; `"core"` and `"system"` are reserved). Plugins never manage users or roles directly—they always operate against the space bound to the active request.
- **Resource URI**: One syntax serves both authorization targets and cross-plugin deep links:

  ```text
  lazytuihub://<space>/<pluginKey>[/<subpath...>]
  ```

  Canonical authorization URIs forbid `?query` and `#fragment` (max `2048` printable ASCII chars); navigation deep links may append query parameters and fragments.

### Startup Anti-Collision Guardrails

Startup validation rejects a plugin (`failed`) if it violates any of these boundaries:

- Permission declarations (`Pages.RequiredReadResource`, `FilesystemBrowsePermissions`, node `DataAccess`) target another plugin's prefix;
- An unkeyed `HttpClient` or `HttpMessageHandler` is registered in the shared DI container;
- `DeclaredPage.Id` uses the reserved name `"assets"`;
- Direct writes touch `_sys_*` host tables (all plugin tables and indexes must use `PluginDb` prefixes).
