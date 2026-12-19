---
title: Runtime Model & Four-Quadrant Routing
description: Understand the in-process cold-start trust model, four-quadrant Web/API namespaces, and how one assembly loads across four process modes.
sidebar_position: 1
---

LazyTuiHub runs plugins as **in-process cold-start trusted modules**: the host and all active plugins share a single .NET 10 process and DI container, wired once at boot without runtime hot-reload or unloading.

This trade-off gives plugins zero-serialization C# collaboration and avoids cross-process RPC operations for a self-hosted personal hub. The flip side is **no in-process security sandbox**: host isolation enforces anti-collision and safety guardrails rather than isolating untrusted code.

## Four-Quadrant URL Boundaries

All browser and HTTP traffic is partitioned into four disjoint namespaces at the host layer:

```mermaid
flowchart LR
    Client["Browser / CLI / Client"] --> Host["LazyTuiHub Host"]
    Host --> Q1["Host Frontend<br/>/, /assets/*, /open, /settings"]
    Host --> Q2["Host API<br/>/api/v1/*, /api/v1/events"]
    Host --> Q3["Plugin Frontend<br/>/plugins/{pluginId}/{pageId}/*<br/>/plugins/{pluginId}/assets/*"]
    Host --> Q4["Plugin API<br/>/api/plugins/{pluginId}/*"]
```

| Quadrant | URL Namespace | Key Boundaries |
| --- | --- | --- |
| **Host Frontend** | `/`, `/assets/*`, `/open`, `/nodes`, `/workflows`, `/operations`, `/settings` | Host SPA shell; `/open?uri=...` resolves `lazytuihub://` deep links to plugin pages. |
| **Host API** | `/api/v1/*`, `/api/v1/events` | Sessions, control plane, and SSE stream; requires HTTPS + auth + `no-store` when `Access:Enabled=true`. |
| **Plugin Frontend** | `/plugins/{pluginId}/{pageId}/*`, `/plugins/{pluginId}/assets/*` | `"assets"` is reserved and rejected as a page ID; static bundles serve only while `active` and return `404` without SPA fallback otherwise. |
| **Plugin API** | `/api/plugins/{pluginId}/*` | Unrestricted wire format for third-party plugins (REST, JSON, RPC, or streaming); inherits HTTPS, Bearer auth (or read-only `?ticket=`), `X-LazyTuiHub-Space`, and inactive `404`. |

## Four Process Loading Modes

One plugin DLL serves all host modes according to the `PluginEntryPoint` declarations (`Server` and optional `Client`) in `.csproj`:

| Process Mode | Loaded Entry Points | Practical Differences |
| --- | --- | --- |
| **Primary Web Host** | `Server` (`IApplicationPlugin`) | Wires services, migrations, HTTP routes, workflows, tasks, and embedded Web assets. |
| **Headless Worker** (`--worker=true`) | `Server` (`IApplicationPlugin`) | Maps no Web UI and runs repeatable workflow nodes; targets Windows 7 SP1 x64 as the headless floor. |
| **Local CLI** (`--cli`) | `Server` and `Client` | Executes `[Capability]` actions in-process and runs maintenance-mode hooks for disabled plugins. |
| **Remote CLI** (`LazyTuiHub.Cli --endpoint`) | `Client` only (`IPluginFrontend`) | Skips server storage and workflows; implement `Client` only when remote CLI access is needed. |

> **Tip**: Web-only services such as `IWebEventBroadcaster` and `IMediaTicketService` may be absent in headless CLI or worker modes—inject them as nullable types.
