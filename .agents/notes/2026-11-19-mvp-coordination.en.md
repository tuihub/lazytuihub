---
status: proposed
category: architecture
---
# MVP fixed primary and task coordination

English | [中文](2026-11-19-mvp-coordination.zh.md)

## Effective contract and boundaries

One fixed primary owns all workflow planning, scheduling, account resource bindings, and the full set of deployment business plugins; when the primary is offline, the system is unavailable. It hosts the isolated account service ([account identity](2026-11-19-mvp-account-identity.en.md)) and executes every step locally whenever it holds the required resources and permissions, delegating only when local execution cannot satisfy a step and the operation permits fallback ([framework](2026-11-17-mvp-framework.en.md) · [API transport and routing](2026-12-16-api-transport-and-routing.en.md)).

### Worker eligibility and current push prototype

- **Exact plugin parity**: Every worker participating in execution must carry the exact same set of plugin IDs and versions as the primary; missing plugins, extra plugins, or version mismatches exclude the worker from dispatch with explicit diagnostics. Workers independently advertise their resources and exported packet operations. Clients connecting directly to a remote service continue using user sessions without device enrollment.
- **Current implemented push protocol**: [WorkflowRuntime](../../src/LazyTuiHub.Plugins/Workflows/WorkflowRuntime.cs) validates workflows against local node descriptors; the coordinator queries peer inventories via `GET /api/v1:describeWorker` and dispatches packets via `POST /api/v1:executePacket` ([worker_service.proto](../../src/LazyTuiHub.Api/Protos/lazytuihub/execution/v1/worker_service.proto) · [WorkerEndpoint](../../src/LazyTuiHub/Execution/WorkerEndpoint.cs)). Human AuthN and AuthZ terminate exclusively on the Primary: in account mode, repeatable transforms filter candidates by `core/devices/<device>/jobs` grants while owner-bound writes check the business `DataAccess` URI and authoritative `workspace.primary` binding. [WorkerPeer](../../src/LazyTuiHub/Execution/WorkerPeer.cs) always transmits `X-LazyTuiHub-Space` (default `"local"`) over cluster peer credentials, so workers never need `Access:Enabled=true` or human user/policy tables; workers retain local physical autonomy via exported operations, local storage, and optional `Cluster:AllowedSpaces` allow-lists.

### Planning inputs and placement rules

| Input | Source | Planning decision |
| --- | --- | --- |
| Logical graph, ports, and resource requirements | Workflow-defining plugin and node contracts | Dataflow edges and capabilities needed per step |
| Effective URI permissions | Primary account service | Whether the acting principal and grants authorize each access |
| Resource bindings, device inventory, and reachability | Primary and enrolled workers | Authoritative data host and eligible workers exporting required operations |

- The primary records acting principal, target account, and grant on each run; new, retried, and fallback attempts evaluate those same run permissions.
- Authoritative resource bindings locate data services (e.g., an article library bound to node C); business data access checks the data URI (not general job access on C), while device compute/network capabilities check their capability URI.
- Local-first rule: run on the primary whenever eligible; delegate directly when a binding excludes the primary, or fail over to an eligible worker after a local availability failure only for repeatable operations. When a bound host is offline, retain the binding and diagnose unavailability.

## Key design trade-offs

- **Pull-based worker polling (target coordination protocol)**: Inspired by GitLab Runner (long polling), HTCondor (separating job requirements from advertised resource offers), and Syncthing (endpoint identity preserved across relays):
  1. Enrolled workers authenticate with device identity over HTTPS to report resources and long-poll the primary for work (distinct from enrollment code polling).
  2. Primary persists each attempt (`account`, `run`, `step`, `device`, `operation`, `resource`), rechecks device identity, URI grants, and bindings immediately before delivery, and atomically records dispatch so concurrent polls never duplicate delivery; only worker acknowledgment establishes receipt.
  3. Workers verify target, operation, account scope, and local export rules, reporting receipts under device identity + attempt ID. Primary accepts transitions only from the assigned device; duplicate receipts return recorded state; late receipts never overwrite newer attempts.
  4. On disconnect or restart, primary reconciles persisted attempts first: repeatable operations may create a new attempt on another eligible worker, while potentially delivered owner-bound writes stay `outcome unknown` until reconciled against the owner's record—never auto-resent. Revoking a credential blocks new claims/fallbacks, requests cooperative cancellation, and rejects late receipts.
- **Separate streaming sessions and relays**: First transport claims discrete work units via polling and returns results over HTTPS. Future continuous streaming assignments claim an authorized endpoint/session and open a persistent connection (e.g., WebSocket) carrying backpressure and cancellation. Relays forward encrypted traffic without changing the target device identity on plans or receipts.
- **Worker autonomy & future multi-primary discipline**: Keeping human AuthN/AuthZ strictly terminated on each Primary and limiting workers to device trust, local exported capabilities, and workspace-space scoping (`Cluster:AllowedSpaces`) ensures local host control always takes precedence and confines any future multi-primary pairing/quota extensions to host `Execution/` without importing foreign account systems into workers.

## Open and target scope

Cross-device plugin inventory enforcement, durable pull-polling & attempt storage, revocation-driven cooperative cancellation, persistent streaming sessions, and relays remain to be implemented. Acceptance cases for target coordination:
- Primary M executes Bob's feed fetch, parse, and article store locally even when an idle eligible worker exists.
- With identical plugins on M, B, and C, a feed reachable only from B, and Bob's library bound to C: M plans and drives the run, delegates fetch to B, parses locally, and assigns the write to C under the library URI (without requiring general job access to C).
- Missing, extra, or mismatched plugin versions on a worker are diagnosed and block dispatch until parity is restored.
- Missing or revoked device-use grants exclude B from planning, fallback, and waiting polls; diagnostics distinguish permission failure, missing resource, and offline host.
- If C commits a write, loses its receipt, and M restarts before C reconnects, M accepts C's receipt for the original attempt without issuing a second write, keeping unresolved writes `outcome unknown`.
