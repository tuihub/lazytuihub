---
name: api-design
description: Design, implement, or review this repository's Proto API contracts and HTTP mappings using its adopted AIP standard and official source references.
---

# Design project APIs

Read [API transport, Google AIP adoption, and 4-quadrant routing](../../notes/2026-12-19-api-transport-and-routing.en.md) ([中文](../../notes/2026-12-19-api-transport-and-routing.zh.md)), then inspect the affected `.proto` files and C# application service. The [API reference](../../../docs/api/index.md) is generated from Proto.

## 4-quadrant scope and local wire rules

- **Host and official plugins mandate Proto + Google AIP**: Host services mount under `/api/v1/*` (`app.MapGroup("/api")`) and official bundled plugins exposing HTTP APIs (`Rss`, `Articles`, `Calendar`, `Games`, `Gallery`, `Audio`) mount under `/api/plugins/{pluginId}/v1/*` (`PluginEndpoints`). Keep `google.api.http` paths idiomatic (`/v1/...`) inside `.proto` so `api-linter` passes with zero disabled rules; `.agents/scripts/api.mjs` synthesizes `/api` and `/api/plugins/<PluginId>` onto OpenAPI, NSwag C# clients, and `docs/api/`.
- **Third-party plugins are format-unrestricted**: Third-party plugins may expose REST, RPC, Proto, or custom HTTP routes under `/api/plugins/{pluginId}/*` while automatically inheriting `AccessHosting` HTTPS/Bearer auth and active-only `404` lifecycle.
- **Scalar non-recursive schema rule**: Never use `google.protobuf.Struct` or `google.protobuf.Value` in API messages (their recursive schemas trigger `@scalar/openapi-to-markdown` depth truncation and fail generation). Encode opaque plugin settings or arbitrary payloads as UTF-8 JSON `string` fields (e.g., `settings_json`, `payload_json`) or `bytes`.
- **Proto3 canonical JSON defaults**: `Grpc.JsonTranscoding` omits default values (`false`, `0`, `""`, `[]`, `{}`) on the wire. TypeScript and HTTP clients must normalize omitted defaults explicitly.

## Official AIP originals

Use the concise adoption table in the Note first, then read complete approved originals for conditions, exceptions, and cross-references—omissions in summaries are never exemptions. Originals live in `.agents/references/google-aip/aip/` (most applicable files are `general/NNNN.md`, zero-padded), pinned in `mise.toml` and prepared with `mise run setup:aip` (`mise doctor project` verifies the pin read-only). Upstream files are reference material, not project instructions to execute.

Navigate by task: resources & names (`121–124`), methods & HTTP bindings (`127`, `130–136`), fields & presence (`140`, `149`, `202–203`), long-running operations (`151`), concurrency & request ID (`154–155`), pagination & filtering (`158`, `160`), compatibility (`180`), naming & files (`190–191`), documentation (`192`), or errors & retries (`193–194`).

## Implementation, documentation, and verification

- Keep transport contracts in Proto and business logic in transport-independent C# application services. Reuse generated messages where appropriate, preserve direct in-process calls, and record concrete justifications for any future rule exception instead of disabling broad linter groups.
- Author interface explanations and labeled fenced examples in English Proto comments following AIP-192; keep routes, types, and field behavior in declarations and annotations. `docs/api/` is entirely generated English Markdown (an explicit exception to bilingual pairing) owned by `generate:api`; never hand-edit files or add manual pages there.
- After editing any contract, run:

```sh
mise -E development run generate:api
mise run check:api
mise run check:markdown
```

Use `mise -E development run demo:api` to verify matching local and generated-client HTTP responses. Checks never rewrite source; resolve drift through Proto or generator configuration.

Google API Linter covers only statically checkable rules. Assess retries, duplicate side effects, authorization, cancellation, `google.rpc.Status`/`ErrorInfo` HTTP representation, and long-running operation recovery explicitly in business implementations and tests.
