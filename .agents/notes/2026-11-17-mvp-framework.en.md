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
| Business plugins | Own domain tables, constraints, business services, transport adapters, and reusable node registrations. RSS owns subscriptions, fetch observations, and RSS/Atom parsing (`ArticleDraft` output); Articles accepts `ArticleDraft` from any producer and owns durable article identity, FTS5 indexing, and read state. |
| Framework core (`src/LazyTuiHub.Framework/`) | Owns generic data associations, node/connection declarations, resource inventories, plan generation/execution (`NodeRegistry`, `PipelinePlanner`, `PipelineRunner`), transport, synchronized delivery, fan-out, backpressure, and execution diagnostics. |
| Shared node library (`src/LazyTuiHub.Nodes/`) & Core plugin | `LazyTuiHub.Nodes` provides shared payload types and `Source`/`Transform`/`Sink` registration helpers. `Core` implements `builtin.timer` and `builtin.http-fetch` through the standard plugin registration contract. |
| Host & adapters (`src/LazyTuiHub/`, `src/LazyTuiHub.Plugins/`, `src/LazyTuiHub.Web/`) | Composes plugins, persists workflow graphs in SQLite (`WorkflowRuntime`), and exposes business operations via CLI, Web UI, and Proto HTTP without requiring end users to understand graphs. |

### Workflow composition, publication, and planning

- **Optional graph composition**: Plugins may call business services directly or compose operations as workflows (e.g., `rss.ingest` connecting RSS fetch/parse to Articles without a hard plugin dependency). End users invoke business actions (such as refreshing a feed) without graph knowledge; graph inspection/editing (`--command workflow` and Host `/workflows`) serves plugin development and diagnostics.
- **Reader domain invariants**: Subscriptions are created before their first fetch (showing URI host until streaming parse discovers feed title; fetched titles are stored separately from user rename overrides so refreshes never overwrite renames; failed first fetches stay retryable). Articles deduplicate by `(source, stable entry ID)`, updating content while preserving article ID and read state; article search runs quoted text through FTS5 together with source, read-state, and time filters.
- **Atomic business publication**: Plugins commit business changes and framework metadata/relationships together in one database transaction ([RSS workflow](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssModule.cs) · [Article storage](../../plugins/LazyTuiHub.Plugin.TuiHub.Articles/Backend/ArticleStore.cs)). Downstream nodes may consume streamed in-memory items immediately (e.g., per-article commits so partial refreshes remain readable, or per-feed commits).
- **Four-layer execution model**:
  1. **Logical workflow**: Nodes, named ports, edges (`PipelineEdge`), settings, and extra `requires` resources—free of device IDs or transfer steps.
  2. **Resource inventory**: Configured resources and exported packet operations advertised independently per execution instance.
  3. **Execution plan (`PipelinePlan`)**: Validates ports, types, delivery modes, DAG acyclicity, resource bindings, and placement. Generated on save (preserving missing-plugin nodes with diagnostics) and refreshed at execution time rather than trusting stale availability.
  4. **Run progress**: Transient runtime events reporting instance attempts, waiting ports, group readiness, completion, cancellation, and failure causes.

### Fixed-primary and remote execution rules

- One fixed primary owns planning, scheduling, and all supported business plugins; when the primary is offline, the system is unavailable. Workers must match the primary's plugin IDs and versions and advertise resources separately.
- **Local-first fallback**: The primary executes steps locally whenever eligible. For repeatable single-input/single-output stream transforms, the executor tries the local instance first and then eligible workers ordered by instance ID, failing over per packet on availability failures (`UNAVAILABLE`) while stopping immediately on terminal rejection or cancellation.
- **Owner-bound writes**: Operations bound to a resource owner (such as `articles.store` requiring `workspace.primary`) require exactly one eligible owner; missing or conflicting owners block planning. The coordinator sends one application-level attempt and reports `UnconfirmedExecutionException` / `OUTCOME_UNKNOWN` if confirmation is lost—timeouts never prove non-execution.

## Key design trade-offs

- **Two independent relationship graphs**: Keep persistent *data associations* (referencing objects across plugins without flattening tables into a universal document store) separate from *processing connections* between node ports. Persistent IDs, runtime `DataReference` payloads (not a distributed object-store pointer), and synchronized message keys serve distinct roles.
- **Domain-owned semantics**: Framework core never infers idempotency, retries, or deduplication from node names, RSS types, or a boolean flag. Business nodes own side effects and retry safety.
- **In-process zero-copy vs remote transfer**: Local dispatch shares object references under a read-only contract; remote dispatch transfers typed JSON payloads with their `DataReference` while the coordinator retains the graph, bounded queues, and synchronized groups.
- **Explainability over opaque logs**: Plans explain placement, candidates, and unreachable peers; runtime progress identifies which node, key, and port is waiting or failed. Reproducing a run requires retained inputs, config, node implementation, and consumed synchronized input order—re-fetching an external URL is not replay, and recording a run does not establish exactly-once guarantees.
- **Design influences**: Inspired selectively by ComfyUI (declared nodes/ports), Ray Data (logical/physical plan and reference separation without its object store), and Flink (continuous dataflow/backpressure without its checkpoint/event-time stack).

## Open and target scope

Implemented and covered by `demo:workflow`, `demo:rss`, `test:multinode` (Docker asymmetric network, per-source failover, resource add/withdraw, remote primary writes), and `mise run test`. Open items for later increments: durable run history and replay, capacity scheduling and pending-input budgets, dynamic membership during active plans, feedback cycles, cross-device synchronized ports, and per-node DAO resource binding.
