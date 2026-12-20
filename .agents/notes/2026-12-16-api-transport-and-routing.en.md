---
status: archived
category: architecture
superseded_by:
  - 2026-12-19-api-transport-and-routing.en.md
---
# API transport, Google AIP adoption, and 4-quadrant routing

English | [中文](2026-12-16-api-transport-and-routing.zh.md)

## Status and scope

This Note is the complete successor to [API transport, Google AIP adoption, and 4-quadrant routing (2026-12-13)](2026-12-13-api-transport-and-routing.en.md) (and transitively [API transport, Google AIP adoption, and 4-quadrant routing (2026-12-12)](2026-12-12-api-transport-and-routing.en.md) and [Proto contracts and HTTP communication](2026-11-15-protobuf-api-contract.en.md) alongside [.NET toolchain and product delivery](2026-12-12-dotnet-toolchain-delivery.en.md)). It records the implemented protocol, Google AIP adoption, code/reference generation pipeline, compact RFC 3986 resource URI grammar, and 4-quadrant URL routing architecture after expanding `ControlService` to 26 RPCs, shipping `Gallery` and `Audio` with optional signed `/media/*` routes, unifying workspace data partitions under `Space` (`X-LazyTuiHub-Space`), and adding the `/open` deep-link bridge and space- and permission-scoped SSE delivery.

LazyTuiHub is a monolithic application containing both client and server. In-process calls invoke C# application services directly, while remote calls cross the public internet over conventional HTTP/JSON (public clients are not required to use gRPC) and must handle network failures like any client/server application. Business logic is often complex rather than plain CRUD; generation covers contracts and transport boilerplate, while C# implements business rules, authorization, transactions, and workflows. Product and deployment baselines continue to follow [repository initialization](2026-11-15-repository-initialization.en.md) and [.NET toolchain and product delivery](2026-12-12-dotnet-toolchain-delivery.en.md).

## 4-quadrant URL and protocol architecture

The host partitions browser navigation, host APIs, plugin UI assets, and plugin APIs into four non-overlapping URL quadrants:

| Quadrant | URL namespace | Owner and protocol contract |
| --- | --- | --- |
| Host Frontend | `/`, `/assets/*`, `/open`, `/nodes`, `/workflows`, `/operations`, `/settings` | Embedded Host SPA served by `WebShellHosting` with SPA `GET`/`HEAD` fallback and strong SHA-256 `ETag`. `/open?uri=...` bridges `lazytuihub://...` resource deep-links into the SPA. Non-SPA prefixes (`/api`, `/api/*`, `/lazytuihub.*`) never fall back to `index.html`. |
| Host Backend API | `/api/v1/*`, `/api/v1/events` | Host gRPC JSON Transcoding services mounted via `app.MapGroup("/api")` (`SessionService`, `WorkerService`, and 26-RPC `ControlService`), plus the space- and permission-scoped SSE live push stream at `/api/v1/events`. Mandates Proto + Google AIP. |
| Plugin Frontend | `/plugins/{pluginId}/{pageId}/*`, `/plugins/{pluginId}/assets/*` | Browser SPA routes under `/plugins/{pluginId}/{pageId}/*` (page ID `"assets"` is reserved and rejected by `PluginRuntime.ValidateContributions`) plus active-only embedded static bundles at `/plugins/{pluginId}/assets/*` (returning `404` when inactive or missing, never SPA fallback). |
| Plugin Backend API | `/api/plugins/{pluginId}/*` | `PluginEndpoints` commits each active plugin's buffered `DataSources` into `parent.MapGroup("/api/plugins/{pluginId}")`. Official bundled plugins exposing HTTP APIs (`Rss`, `Articles`, `Calendar`, `Games`, `Gallery`, `Audio`; `Core` provides built-in workflow nodes without public HTTP endpoints) uniformly use Proto + Google AIP under `/api/plugins/{pluginId}/v1/*` plus optional `/media/*` Range/thumbnail routes. Third-party plugins are format-unrestricted (REST, RPC, Proto, or custom HTTP) under `/api/plugins/{pluginId}/*`. |

When `Access:Enabled=true`, [AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs) enforces HTTPS (`403` on plain HTTP), pluggable `IAuthProvider` verification (`Authorization: Bearer <token>` sessions, `lthk_*` API keys, trusted reverse-proxy ForwardAuth headers, or plugin providers; plus signed read-only `GET`/`HEAD` `?ticket=` media tokens issued via `IMediaTicketService`), optional `X-LazyTuiHub-Space` space selection, and `Cache-Control: no-store` on every `/api/*` and `/lazytuihub.*` path. Unauthenticated access is permitted solely for `POST /api/v1/sessions:authenticateUser` (and its gRPC route `/api/lazytuihub.access.v1.SessionService/AuthenticateUser`), `GET`/`HEAD /api/v1/workspace:inspectWorkspaceStatus`, and public static/SPA paths (`WebRouteGuard.IsPublicStaticOrSpaPath`). Under `Access:Enabled=false`, requests flow through the built-in `local` auth/permission providers while honoring `X-LazyTuiHub-Space` across user-created local data spaces. Third-party plugin endpoints under `/api/plugins/{pluginId}/*` automatically inherit this HTTPS/auth gateway and active-only `404` lifecycle without custom auth plumbing.

## Contracts, Google AIP adoption, and official originals

For the Host and all official bundled plugins exposing HTTP APIs, Proto is the single handwritten source for transport contracts, declaring requests, responses, service methods, and `google.api.http` mappings. C# message types, OpenAPI, HTTP clients, and API reference Markdown derive from Proto rather than becoming separately maintained definitions. Generators must not overwrite handwritten business code, and derived outputs are never edited manually.

Organize service methods around business intent: use standard resource methods where their semantics fit, and custom actions ([AIP-136](https://google.aip.dev/136)) for complex operations such as publishing, synchronization, or workflow execution. Do not split business workflows into database CRUD calls for clients to assemble, or generate business/persistence implementations from data models.

| Topic | Adopted requirement and local applicability | Original |
| --- | --- | --- |
| Resources | Model identifiable business objects and relationships, not database tables. Follow consistent resource names and references; Host and official plugins align their compact `lazytuihub://<space>/<pluginKey>/<collection>[/<id>]` resource URIs with plural AIP-122 collection names while third-party plugins may use any valid RFC 3986 subpath under their own `<pluginKey>` prefix. | [121](https://google.aip.dev/121), [122](https://google.aip.dev/122), [123](https://google.aip.dev/123) |
| Methods | Use standard methods where semantics fit; represent complex business intent with custom actions and dedicated request/response messages. | [130](https://google.aip.dev/130), [136](https://google.aip.dev/136) |
| HTTP bindings | Declare methods, paths, and request bindings in `google.api.http`. Choose HTTP verbs for reads, mutations, and stateless computation. Follow Protobuf canonical JSON field names and types instead of mixing ordinary DTO serialization. | [127](https://google.aip.dev/127), [136](https://google.aip.dev/136) |
| Fields | Use consistent names and accurate comments, marking `REQUIRED`, `OPTIONAL`, and `OUTPUT_ONLY`. Select presence semantics when omission must differ from an explicit value. | [140](https://google.aip.dev/140), [149](https://google.aip.dev/149), [203](https://google.aip.dev/203) |
| Documentation | Describe services, methods, messages, fields, enums, and values in English Proto comments. Explain defaults, side effects, idempotency, errors, and labeled fenced examples using supported CommonMark without headings, tables, or raw HTML. | [192](https://google.aip.dev/192) |
| Idempotency & retries | Provide `request_id` for commands needing deduplication and reuse it on retries. Define requiredness and scope per operation. Automatically retry only safe requests and retryable errors, honoring cancellation and deadlines. | [155](https://google.aip.dev/155), [194](https://google.aip.dev/194) |
| Concurrency | Apply ETag preconditions where mutations depend on existing resource state; design concurrency separately from request deduplication. | [154](https://google.aip.dev/154) |
| Long-running work | Use `google.longrunning.Operation` and query endpoints for continuing work. A C# `Task` alone does not establish a long-running business operation; state must remain queryable across disconnects within the agreed recovery scope. | [151](https://google.aip.dev/151) |
| Errors | Follow `google.rpc.Status`, canonical codes, and `ErrorInfo`; clients rely on stable machine-readable details rather than parsing error messages. | [193](https://google.aip.dev/193) |
| Collection queries | Apply pagination or filtering where collections need them; returning a list alone does not justify arbitrary limits. | [158](https://google.aip.dev/158), [160](https://google.aip.dev/160) |
| Naming & evolution | Follow Proto file, package, message, and method conventions. Preserve field numbers and review changes against promised compatibility; wording or implementation changes do not justify a new API version. | [180](https://google.aip.dev/180), [190](https://google.aip.dev/190), [191](https://google.aip.dev/191) |

Preserve original requirement levels (`MUST`, `SHOULD`, `MAY`), conditions, and exceptions; omissions in this summary are never exemptions. Google internal governance and Cloud/Workspace product rules do not automatically apply. Use the [API design skill](../skills/api-design/SKILL.md) to navigate task-relevant originals.

`aip_repository` and `aip_revision` in [mise.toml](../../mise.toml) are the single source of truth for the official AIP baseline. `mise run setup:aip` clones the originals into the Git- and remark-ignored `.agents/references/google-aip/` directory (`aip/general/NNNN.md`, e.g., `aip/general/0155.md`). Existing checkouts switch revisions only when the origin matches and the worktree is clean, preserving local edits; repeated runs reuse the checkout without silently tracking upstream HEAD. `mise doctor project` validates origin, commit, and worktree read-only. Updates explicitly bump `aip_revision`, rerun setup, and review affected rules without introducing an excerpt mirror or sync service.

Use [Google API Linter](https://github.com/googleapis/api-linter) (`mise run check:proto`, running `api-linter --set-exit-status`) directly on Proto sources with all default rules enabled and zero disabled rule groups or example exemptions. `java_package` follows AIP-191 and `go_package` supports `protoc-gen-openapi`; no Java or Go product code is generated. Future rule exceptions must record the specific rule, API, and justification. Static lint checks neither complete AIP compliance nor runtime reliability.

## Local wire, schema, and prefix rules

- **Idiomatic `.proto` paths with synthesized prefixes**: Every `.proto` declares clean `/v1/...` `google.api.http` bindings so Google API Linter runs with zero disabled rules. At generation time, [.agents/scripts/api.mjs](../scripts/api.mjs) synthesizes `/api` onto Host services (`src/LazyTuiHub.Api/Protos/...`) and `/api/plugins/<PluginId>` onto plugin services (`plugins/*/Api/Protos/...`) in `src/LazyTuiHub.Api/Generated/openapi.yaml`, NSwag C# clients, and `docs/api/`, matching the runtime `MapGroup` prefixes exactly.
- **Compact RFC 3986 resource URIs and prefix locking**: Canonical ACL and resource URIs ([ResourceUri](../../src/LazyTuiHub.Framework/Access/ResourceUri.cs)) use `lazytuihub://<space>[/<pluginKey>[/<subpath...>]]` and `lazytuihub://core/...` (`<= 2048` printable ASCII characters, DNS-label `<space>`, lossless `<pluginKey>` omitting `"lazytuihub.plugin."`, canonical percent-encoding, no `?query`/`#fragment` in stored ACL URIs; optional `?node=` and view-hint `?query` parameters belong exclusively to the DeepLink layer). `PluginRuntime.ValidateContributions` enforces that plugins declare pages, filesystem browse permissions, and workflow node `DataAccess` solely under their own plugin prefix. Official plugins align `<subpath...>` to AIP-122 collections (`items`, `works`, `games`, `feeds`, `articles`, `calendars`, `origins`, `connections`), while third-party plugins are free to use any valid RFC 3986 subpath.
- **Scalar non-recursive schema rule**: `@scalar/openapi-to-markdown` enforces finite schema expansion depth and [api-docs.mjs](../scripts/api-docs.mjs) fails generation if truncation occurs. Avoid `google.protobuf.Struct` and `google.protobuf.Value` (whose self-recursive OpenAPI schemas trigger truncation); represent opaque plugin settings or arbitrary workflow/capability payloads as UTF-8 JSON `string` fields (e.g., `settings_json`, `payload_json`) or `bytes`.
- **Proto3 canonical JSON default omission**: `Microsoft.AspNetCore.Grpc.JsonTranscoding` uses Proto3 canonical JSON formatting, omitting fields with default values (`false`, `0`, `""`, empty repeated arrays `[]`, empty maps `{}`). TypeScript and HTTP clients must explicitly normalize missing default fields rather than expecting ordinary DTO null/zero serialization.
- **ASP.NET Core `google.rpc.Status` representation**: ASP.NET Core JSON transcoding serializes `google.rpc.Status` with `ErrorInfo` details directly as the HTTP JSON body, which differs from AIP-193's outer HTTP `{"error": ...}` envelope and HTTP status-code field. [ApiErrors](../../src/LazyTuiHub.Api.Hosting/ApiErrors.cs) translates domain/pipeline exceptions into canonical gRPC codes and `ErrorInfo` reasons; clients inspect status codes and `ErrorInfo` rather than message strings.

## Generation pipeline and API reference

| Stage | Tool and boundary |
| --- | --- |
| Contract lint | `api-linter --set-exit-status` reads Proto sources directly; C# interfaces and OpenAPI do not substitute for it. |
| C# messages & service bases | `protoc` and `Grpc.Tools` generate messages and service bases into `obj/` at .NET build time (untracked). |
| HTTP server entry points | [Microsoft.AspNetCore.Grpc.JsonTranscoding](https://learn.microsoft.com/en-us/aspnet/core/grpc/json-transcoding?view=aspnetcore-10.0) handles HTTP/1.1, HTTP/2, parameter binding, and JSON encoding in-process without MVC controllers or a separate gateway. (`Microsoft.AspNetCore.Grpc.Swagger` is deprecated with no direct replacement; [deprecation notice](https://learn.microsoft.com/en-us/aspnet/core/grpc/json-transcoding-openapi?view=aspnetcore-10.0).) |
| OpenAPI | `google/gnostic`'s `protoc-gen-openapi` derives `src/LazyTuiHub.Api/Generated/openapi.yaml`, prefixed by `api.mjs`. |
| C# HTTP clients & bindings | `NSwag` (pinned in `dotnet-tools.json`, runtime derived from `global.json`) generates clients from derived OpenAPI because `Grpc.Tools`'s default client speaks gRPC rather than HTTP/JSON. For unary services declaring `requestInterface` in `Frontend/http-client.json`, `api-bindings.mjs` emits request overloads alongside the client in `Frontend/Generated` plus shared resource-name parsers and forwarding gRPC endpoints in `Api/Generated` (registered via `MapGrpcService`). Prefixing relative paths with `./` prevents `.NET` from parsing custom-method colons as URI schemes; any NSwag instance partial callback may locally suppress CA1822 with justification without altering global rules. |
| API reference | `@scalar/openapi-to-markdown` renders `docs/api/` English Markdown from derived OpenAPI, linking nested models and substituting deterministic placeholder dates on the renderer's input copy only. |
| Business logic | Handwrite domain rules, authorization, transactions, and workflows in C#. |

`docs/api/` is entirely generated English Markdown, explicitly exempt from bilingual naming and pairing; all other Markdown lint rules and the repository 1 MiB file limit remain active. Generation ([index](../../docs/api/index.md)) owns the complete directory and removes obsolete pages; detected truncation fails generation. Website rendering and deployment are outside scope.

Tools are managed by `mise` (Go, `protoc`, `api-linter`, `protoc-gen-openapi` in `mise.toml`; `NSwag` in `dotnet-tools.json`; `@scalar/openapi-to-markdown` in `package.json`; runtime/compiler packages via NuGet). After Proto edits:

```sh
mise -E development run generate:api
mise run check:api
mise -E development run demo:api
```

`mise run check:generated` regenerates into a temporary directory and compares content and inventory without modifying tracked files, rejecting edited, missing, extra, or stale files; `mise run check:api` combines `check:proto` and `check:generated` and runs inside `mise run check`. `mise -E development run demo:api` verifies matching in-process (`IRssApi`) and generated-client (`RssHttpClient`) HTTP responses against `Rss`'s [RssService](../../docs/api/operations/RssService_GetFeed.md) (`/api/plugins/lazytuihub.plugin.tuihub.rss/v1/feeds`). Generated C# follows [C# lint boundaries](2026-11-15-csharp-lint.en.md): do not hand-format generated output, compilation must pass cleanly, and tracked generated files obey the 1 MiB limit.

## Calls and business boundaries

```text
In-process client -> Local adapter ------------------> C# application service
Public HTTP -> Automatic HTTP endpoint -> Thin service -> C# application service
SSE / Future WebSocket -> Separate adapter ----------> C# application service
```

In-process calls enter C# application services directly without loopback HTTP, JSON serialization, or fake gRPC contexts. Remote entry points adapt transport and forward cancellation to the same application service. Transport-independent C# application interfaces (such as `IRssApi`, `IArticleApi`, and `ICalendarApi`) connect local services and generated HTTP clients; custom interface generation is considered only when concrete duplication warrants it, without building a general RPC framework.

Application services may reuse generated Proto message types and separate domain objects where business needs justify it. Validation, resource-name parsing (e.g., rejecting empty `feeds/` before HTTP dispatch), authorization, and idempotency live on the shared path; local calls must never rely on HTTP binding to enforce invariants. A unified API shares operations and results without erasing network failure modes: remote adapters must distinguish business rejection, communication failure, and unknown write outcomes—a timeout or disconnect never proves the server did not execute a mutation.

## Public-network reliability

These adopted constraints apply whenever the corresponding business or public-network scenario is introduced (and are verified directly rather than assumed from passing static lint or stateless endpoints):

- **Request identification ([AIP-155](https://google.aip.dev/155))**: Supply `request_id` on commands requiring deduplication. Reuse the identifier across retries of one business intent and issue a new one for a new intent. `request_id` belongs to the request rather than the resource; requiredness is chosen per operation.
- **Idempotent execution**: Deduplicate within an explicit caller/tenant, operation, and `request_id` scope, verifying business parameters so distinct intents are not conflated. Successful duplicates return the previous result or contractually permitted equivalent; retrying a long-running command returns the same operation object. Define retention and in-progress responses per capability.
- **Commit consistency**: Atomically commit deduplication records and business writes when sharing a database. Design business-specific idempotency and recovery for files, external APIs, or non-transactional side effects; a UUID or in-memory response cache alone does not guarantee exactly-once execution.
- **Retries and cancellation ([AIP-194](https://google.aip.dev/194))**: Retry only semantically safe operations and retryable error categories, using backoff, jitter, and a total call budget. Honor user cancellation and deadlines; propagate cancellation to the server without promising rollback of committed work.
- **Long-running operations ([AIP-151](https://google.aip.dev/151))**: Use `google.longrunning.Operation` and query endpoints when execution outlives a request. Completion must not depend on an uninterrupted connection; persist state to match the agreed disconnect/restart recovery scope (an in-memory `Task` alone is insufficient).
- **Concurrency and errors ([AIP-154](https://google.aip.dev/154), [AIP-193](https://google.aip.dev/193))**: Use ETag preconditions where concurrent updates depend on prior state (distinct from deduplication), and rely on structured status codes and `ErrorInfo`.
- **Type & runtime verification**: When introducing new Proto field shapes (presence, enums, 64-bit integers, timestamps, `Any`), errors, or mutating commands, verify derived OpenAPI types, wire JSON encoding, cancellation propagation, duplicate retries, parameter mismatches, and recovery behavior directly.

## Push events and WebSocket boundaries

| Capability | Official JSON transcoding support |
| --- | --- |
| Ordinary unary requests and responses | Supported. |
| Server-streaming responses | Supported through line-delimited JSON in an HTTP response stream. |
| Client-streaming requests | Not supported. |
| Bidirectional streaming calls | Not supported. |
| Automatic WebSocket endpoint and client generation | Not supported. |

Live host/plugin UI notifications use a dedicated Server-Sent Events (SSE) stream at `GET /api/v1/events` (`WebEventBroadcaster`) carrying `pluginId`-scoped JSON envelopes under the same `/api/*` authentication boundary. Under `Access:Enabled=true`, plugin events are delivered only to subscribers viewing the emitting data space with space management or `lazytuihub://<space>/<pluginKey>` plugin read grants, host operation events require operations write permission, and `access.changed` notifications carry a `null` invalidation payload without leaking usernames, devices, or URIs. Proto `stream` declarations do not select WebSocket transport, and [AIP-127](https://google.aip.dev/127) excludes bidirectional streaming from HTTP mapping requirements.

Future interactive streaming or worker channels may declare event messages in Proto and implement a dedicated WebSocket adapter that reuses C# application services. Reconnection, subscriptions, acknowledgments, ordering, and event cursors/replay must be defined by actual needs; where push notifies operation progress, query endpoints remain authoritative for state recovery after reconnect.
