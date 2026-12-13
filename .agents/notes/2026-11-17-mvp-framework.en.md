---
status: proposed
category: architecture
---
# MVP framework responsibilities and execution plans

English | [中文](2026-11-17-mvp-framework.zh.md)

## Effective contract and boundaries

MVP choices remain provisional until merge into `main`; optimize for the final product without preserving prototype code, graphs, or SQLite schemas, while honoring frozen repository/API Notes ([project conventions](../../AGENTS.md)). Related MVP contracts live in [node execution](2026-11-17-mvp-node-execution.en.md), [trusted plugins](2026-11-17-mvp-plugins.en.md), [storage and DAO](2026-11-17-mvp-storage-dao.en.md), [account identity](2026-11-19-mvp-account-identity.en.md), and [coordination](2026-11-19-mvp-coordination.en.md).

LazyTuiHub is a client/server monolith following [API transport and routing](2026-12-12-api-transport-and-routing.en.md): inexpensive in-process C# calls locally, conventional HTTP/JSON remotely, and separate SSE/WebSocket adaptation for push streams. Internal workflow ports do not automatically become public APIs.

| Layer / module | Responsibility |
| --- | --- |
| Business plugins | Own domain tables, migrations, business services, transport adapters, and code-declared workflows/nodes. Single-plugin local workspace CRUD calls Store directly; cross-plugin and cross-node operations use Workflow by default, while direct non-workflow endpoints/services remain deliberate escape hatches for third-party plugins or complex stateful flows. |
| Framework core (`src/LazyTuiHub.Framework/`) | Strictly domain-agnostic execution kernel owning node/port/connection declarations, resource inventories, plan generation/execution (`NodeRegistry`, `PipelinePlanner`, `PipelineRunner`), transport, synchronized delivery, fan-out, backpressure, and execution diagnostics—never tailored to official-plugin business logic. |
| Shared node library (`src/LazyTuiHub.Nodes/`) & Core plugin | `LazyTuiHub.Nodes` provides generic port/stream registration helpers. `Core` implements generic `builtin.timer` and `builtin.http-fetch` nodes through the standard plugin registration contract. |
| Host & adapters (`src/LazyTuiHub/`, `src/LazyTuiHub.Plugins/`, `src/LazyTuiHub.Web/`) | Composes plugins, holds active code-declared workflows in memory (`WorkflowRuntime`), and exposes business operations via CLI, Web UI, and Proto HTTP without requiring end users to edit or understand graphs. |

### Workflow product boundary, code-owned graphs, and planning

- **Core purpose & read-only Developer Mode inspection**: Workflow exists to **simplify cross-plugin and cross-node operations for plugin authors**. End-user workflow editing is not a requirement; visual graph inspection (`/workflows`) is an edge diagnostic capability preserved as a high-quality read-only DAG & placement viewer behind a Host Settings **Developer Mode** switch ([Web frontend](2026-12-11-mvp-web-frontend.en.md)). Ordinary single-plugin local CRUD calls the plugin's local DAO Store directly without wrapping reads/writes in 2-node dummy pipelines.
- **In-memory code-owned declarations**: Active plugins declare workflows in code on cold start rather than persisting mutable `insert-if-absent` JSON graphs in a SQLite `pipelines` table (`SaveWorkflow` mutation is retired), ensuring plugin upgrades update topologies immediately on restart.
- **Dependency provenance over unowned contract strings**: Cross-plugin workflow connections strictly reuse existing `PluginRelation` (`Requires` / `CompatibleWith`, `PluginVersionRange`, `PluginAlias`), real C# port payload types, and explicit `PluginId` ownership on every `PipelineNode`—never an unowned string contract bus.
- **Reader domain invariants**: Subscriptions are created before their first fetch (showing URI host until streaming parse discovers feed title; fetched titles are stored separately from user rename overrides so refreshes never overwrite renames; failed first fetches stay retryable). Articles deduplicate by `(source, stable entry ID)`, updating content while preserving article ID and read state; article search runs quoted text through FTS5 together with source, read-state, and time filters.
- **Local transactional persistence**: Business plugins commit their domain writes and FTS5 updates atomically via built-in `PluginDb` transactions ([storage and DAO](2026-11-17-mvp-storage-dao.en.md) · [RSS workflow](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssModule.cs) · [Article storage](../../plugins/LazyTuiHub.Plugin.TuiHub.Articles/Backend/ArticleStore.cs)) without global `DataCatalog` / `BusinessStorage` co-registration.
- **Four-layer execution model**:
  1. **Logical workflow**: Code-declared nodes (with explicit `PluginId`), named ports, edges (`PipelineEdge`), settings, and optional `requires` resources—supporting direct boundary input/output feeding on `PipelineRunner` so plugins never need fake `*.query` / `*.output` wrapper nodes.
  2. **Resource inventory**: Each execution instance advertises its configured resources, exported remote operations, and built-in identity resource (`instance:<id>`, plus `workspace.primary` on the workspace host).
  3. **Execution plan (`PipelinePlan`)**: Validates ports, types, delivery modes, DAG acyclicity, resource bindings, and placement using one orthogonal rule (`requirements ⊆ instance.resources`, including optional per-run node `requires` constraints for runtime targeting), refreshed at execution time rather than trusting stale availability.
  4. **Run progress**: Transient runtime events reporting instance attempts, waiting ports, group readiness, completion, cancellation, and failure causes.

### Fixed-primary and remote execution rules

- One fixed primary owns planning, scheduling, local workspace storage (`workspace.primary`), and all supported business plugins; when the primary is offline, the system is unavailable. Workers must match the primary's plugin IDs and versions and advertise resources separately.
- **Uniform multi-port/multi-packet remote execution**: `WorkerService` (over Win7 SP1-compatible HTTP/1.1 JSON) supports `0..N` inputs and `0..M` multi-port packet outputs rather than restricting remote operations to `1-stream-in -> 1-stream-out`, enabling remote `0`-input `Source` nodes, `1 -> N` stream expansions, and multi-port outputs uniformly.
- **Local-first fallback & targeted placement**: The primary executes steps locally whenever eligible. For repeatable remote operations, the executor tries the local instance first and then eligible workers ordered by instance ID, failing over on availability failures (`UNAVAILABLE`) while stopping immediately on terminal rejection or cancellation; adding an optional per-run `instance:<id>` requirement routes a step directly to that instance through the exact same resource rule.
- **Owner-bound writes**: Operations bound to a resource owner (such as `workspace.primary`) require exactly one eligible owner; missing or conflicting owners block planning. The coordinator sends one application-level attempt and reports `UnconfirmedExecutionException` / `OUTCOME_UNKNOWN` if confirmation is lost—timeouts never prove non-execution.

## Key design trade-offs

- **Orthogonal kernel primitives over business-tailored helpers**: Keeping `LazyTuiHub.Framework` free of HTTP, filesystem, or plugin-specific logic prevents framework ossification while allowing any official or third-party plugin to compose cross-plugin and cross-node tasks cleanly.
- **Domain-owned semantics**: Framework core never infers idempotency, retries, or deduplication from node names, RSS types, or a boolean flag. Business nodes own side effects and retry safety.
- **In-process zero-copy vs remote transfer**: Local dispatch shares object references under a read-only contract; remote dispatch transfers typed JSON payloads while the coordinator retains the graph, bounded queues, and synchronized groups.
- **Explainability over opaque logs**: Plans explain placement, candidates, and unreachable peers; runtime progress identifies which node, key, and port is waiting or failed. Reproducing a run requires retained inputs, config, node implementation, and consumed synchronized input order—re-fetching an external URL is not replay, and recording a run does not establish exactly-once guarantees.
- **Design influences**: Inspired selectively by ComfyUI (declared nodes/ports), Ray Data (logical/physical plan separation without its object store), and Flink (continuous dataflow/backpressure without its checkpoint/event-time stack).

## Open and target scope

The current implementation is covered by `demo:workflow`, `demo:rss`, `test:multinode` (Docker asymmetric network, per-source failover, resource add/withdraw, remote primary writes), and `mise run test`. Target Workflow refactor items to land immediately after the DAO refactor: (1) retire `pipelines` SQLite persistence and `SaveWorkflow`, making plugin workflows in-memory code-owned declarations; (2) upgrade `WorkerService` and `PacketOperation` from `1 -> 1` to uniform `0..N` in / `0..M` out over HTTP/1.1 JSON; (3) add automatic `instance:<id>` resource advertisement, optional per-run node `requires`, and direct boundary port ingress/egress on `PipelineRunner`; (4) remove 2-node dummy CRUD pipelines and fake `*.query`/`*.output` adapter nodes, strip hidden DB writes from `rss.parse`, extend `Core`'s generic HTTP node, and update `WorkflowsView` to a read-only visual viewer gated behind Settings Developer Mode. Remaining later-increment items: durable run history and replay, capacity scheduling and pending-input budgets, dynamic membership during active plans, feedback cycles, and cross-device synchronized ports.
