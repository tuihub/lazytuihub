# Project conventions

## Engineering posture and provisional MVP

- **Defensive engineering**: Use [defensive-review](.agents/skills/defensive-review/SKILL.md) and [defensive posture](.agents/notes/2026-11-16-defensive-posture.en.md) for validation, limits, compatibility, dependencies, tests, tooling, and automation; follow real trust boundaries, failure consequences, and maintenance cost. Revise only via a complete `implemented` successor Note before archiving its predecessor.
- **Framework usability**: Every capability must let its intended consumer perform, reason about, and begin diagnosing supported tasks at the offered abstraction ([framework usability](.agents/notes/2026-12-07-framework-usability.en.md)).
- **Third-party Internet access**: Use official remote channels only (dumps, feeds, login APIs, or site frontend APIs honoring `robots.txt`, rate limits, and a truthful LazyTuiHub `User-Agent`); local files are unrestricted ([third-party access](.agents/notes/2026-11-26-third-party-access.en.md)).
- **Provisional MVP**: Until merged into `main`, **no MVP technology, dependency, schema, or boundary is immutable**. Optimize for the final deliverable; sunk effort, rework avoidance, and prototype compatibility are not criteria. Separate misuse, library limits, alternatives, and platform constraints; update `proposed` MVP Notes while honoring frozen Note lifecycles.

## Toolchain, commands, and hard gates

`mise` manages tools from single version sources: `global.json` (.NET 10 LTS), `package.json` (Node.js/pnpm), and `mise.toml` (Go, `protoc`, `api-linter`, `protoc-gen-openapi`, `actionlint`). Use `mise doctor project` for read-only checks ([configuration & portable delivery](.agents/notes/2026-12-19-configuration-and-portable-delivery.en.md) · [Web toolchain & lint](.agents/notes/2026-12-12-web-toolchain-and-lint.en.md)).

```sh
mise install && mise run setup && mise doctor project
mise run check                          # code, api, markdown, notes, commit, test
mise run format:code                    # CSharpier + Biome
mise run run                            # Host HTTP API + embedded Web UI (:5170)
mise run run:cli                        # Local or remote (--endpoint) CLI
mise run pack:sdk                       # Pack standalone LazyTuiHub.Sdk (.local/packages/); verify with verify:sdk
mise run docs:dev                       # Run Docusaurus docs site locally
mise run docs:build                     # Build Docusaurus docs site (zh-Hans)
mise -E development run generate:api    # OpenAPI, NSwag clients, bindings, docs/api/
mise -E development run check:ci        # Linux CI snapshot checks
mise -E development run test:multinode  # Docker network/resource failover suite
mise -E production run release [rid]    # Self-contained JIT .local/release/<rid>/{host,cli}
```

- **Configuration & workspace**: [LazyTuiHub.Configuration](src/LazyTuiHub.Configuration/) merges configuration strictly in three layers (`CLI --<key> > required valid config.toml > compile-time AssemblyMetadata defaults`, zero environment variables, identical keys across TOML and CLI). `workspace` points to the workspace directory (`workspace.db`, `keys/`, `plugins/`, `plugin-data/`, `catalogs/`). Local dev builds inject zero paths (`run`/`run:cli` pass `--config .local/workspace/config.toml`); MVP ships portable releases (`-p:Distribution=portable`) injecting `{AppDir}/config.toml` and `{AppDir}/workspace` beside a bundled default `config.toml`.
- **Hard gates**: `check:files` enforces `<= 1 MiB` per file and `<= 16` directly contained handwritten `.cs` files per directory ([C# layout](.agents/notes/2026-11-25-csharp-directory-layout.en.md)). `check:code` runs C# analyzers (`-warnaserror -p:RequireWebAssets=true`), CSharpier, `jscpd`, `build:web`, Biome, and `tsc --noEmit`. Plain `dotnet build` succeeds without `web/dist/`; `build`, `check:analyzers`, `test`, and `release` build Web assets first.
- **Commits & CI**: Follow [Conventional Commits 1.0.0](https://www.conventionalcommits.org/en/v1.0.0/) (`check:commit`, `setup:hooks`). CI checks `main` snapshots via [.github/workflows/ci.yml](.github/workflows/ci.yml) and [.github/workflows/codeql.yml](.github/workflows/codeql.yml).

## Architecture and 4-quadrant routing

- **Modules**: `src/` owns the standalone bottom-layer plugin contract package (`Sdk`, zero internal `ProjectReference`s, carrying plugin/storage/access/workflow/node/capability contracts in `LazyTuiHub.Sdk` plus optional SQLite helpers in `LazyTuiHub.Sdk.Sqlite`), execution & host-private SQLite core (`Framework`, `Dao`), cold-start plugin runtime (`Plugins`), three-layer configuration (`Configuration`), Proto/HTTP/clients (`Api`, `Api.Hosting`, `Client`), Web shell (`Web`), and host/auth (`LazyTuiHub`); `plugins/` owns `Core`, `Rss`, `Articles`, `Calendar`, `Gallery` (+ Danbooru), `Audio` (+ MusicBrainz), `Games` (+ VNDB), and multi-domain official extensions (`Steam` -> Games/Gallery/Audio, `Gog` -> Games/Gallery/Audio, `Bangumi` -> Games/Audio).

| Quadrant | URL namespace | Contract & auth boundary |
| --- | --- | --- |
| Host Frontend | `/`, `/assets/*`, `/open`, `/nodes`, `/workflows`, `/operations`, `/settings` | Embedded Host SPA (`LazyTuiHub.WebShell/*`), `GET`/`HEAD` fallback, strong SHA-256 `ETag`; `/open?uri=...` bridges `lazytuihub://...` deep-links; public code bundles under `Access:Enabled=true`. |
| Host Backend API | `/api/v1/*`, `/api/v1/events` | Proto + Google AIP (`SessionService`, `WorkerService`, `ControlService`) via `MapGroup("/api")` + SSE `/api/v1/events`. Thin identity kernel (`M:N` principals & workspace data spaces via `X-LazyTuiHub-Space`) with pluggable `IAuthProvider` / `IPermissionProvider` SPIs; under `Access:Enabled=true`, HTTPS + active auth + `no-store` required except `POST /api/v1/sessions:authenticateUser` and `GET`/`HEAD /api/v1/workspace:inspectWorkspaceStatus`. |
| Plugin Frontend | `/plugins/{pluginId}/{pageId}/*`, `/plugins/{pluginId}/assets/*` | SPA page routes (`"assets"` reserved and rejected) + active-only static bundles (`LazyTuiHub.WebUi/*`, `404` when inactive/missing, no SPA fallback). |
| Plugin Backend API | `/api/plugins/{pluginId}/*` | Mounted via `PluginEndpoints`. Official plugins use Proto + Google AIP (`/api/plugins/{pluginId}/v1/*`; `.proto` stays `/v1/...`, prefixed by `api.mjs`) and optional `/media/*` endpoints; third-party plugins are format-unrestricted and inherit HTTPS/Bearer (or signed read-only `GET`/`HEAD` `?ticket=` via `IMediaTicketService`) auth and active-only `404`. |

- **Plugins & Web**: Each `lazytuihub.plugin.<publisher>.<name>` owns one project/DLL (PascalCase default name/namespace; independent `PackageId`), declares `Server`/`Client` entries, and toggles losslessly on cold start. Web configs live in `.agents/web/` (lean `web/`: `package.json`, `src/`, host `index.html`). Official UI uses Vite 8, React 19 Compiler, `@react-spectrum/s2` (`stripAdobeFontsPlugin()` -> zero Adobe Clean / `use.typekit.net`), `react-intl` (`en-US`/`zh-CN` per-bundle `<IntlProvider>`), `@xyflow/react`, `@tanstack/react-query`, and `zustand`. Plugins export native DOM `mount(container, context)` (`.agents/web/plugin-contract.d.ts`) as standalone ESM (third-party UI frameworks unrestricted) with physical storage isolation and object-capability resource nodes (`IPluginStorage` (`ISqlitePluginStorage` / interface-reserved `IPostgreSqlPluginStorage`), `ResourceNode` (`SpaceNode` `//{space}/<pluginKey>` & `GlobalNode` `//core/plugins/<pluginKey>` with lazy `.Child(...)`, read-only `Parent`, and `InitiateAuthorizationAsync`), `IAuthorizationFlowService`, `PluginDataDirectory`, keyed `HttpClient`, `context.{locale,theme,storage,navigation,signal,shortcuts,events,api,access,media,openResource}`, plugin-rooted `<Provider>`, Spectrum 2 modal rules).
- **Capabilities, search, worker floor & review**: Register operations once via `AddCapabilities<T>` / `[Capability]` for CLI and the Web Developer Mode inspector (while `Cmd/Ctrl+K` drives global workspace search via `PluginRegistration.Search` + quick navigation). Windows 7 SP1 x64 is the headless `--worker=true` and CLI floor (same DLLs; no Web UI in worker mode). **Automated checks never replace live browser verification** on UI changes ([Web frontend](.agents/notes/2026-12-11-mvp-web-frontend.en.md)).

## Repository boundaries and agent routing

- **Layout & docs boundary**: `src/`, `plugins/`, `examples/`, `tests/`, `.agents/`, and `docs/`. `examples/` holds runnable reference plugins compiled and verified against public SDK contracts without shipping in production `<BundledPlugin>` releases. `.agents/notes/` is the lightweight evolutionary ledger so agents grasp project history from active Notes without digging through Git history—never read `docs/` as architectural or historical authority. `docs/` is a Docusaurus 3 workspace (`docs/README.md`, single-locale `zh-Hans` under `docs/docs/` with autogenerated sidebar, `sidebar_position`, semantic kebab-case slugs, `title` frontmatter, and `##` top headings, plus generated English `docs/api/` mounted at `/api`) serving users and external plugin developers: keep it faithful to same-version code when public contracts change, hide internal host mechanisms, and maintain zero links between `docs/` and `.agents/` ([docs boundaries & Docusaurus](.agents/notes/2026-12-20-documentation-docusaurus-site.en.md)).
- **Notes lifecycle**: Keep flat bilingual `.en.md`/`.zh.md` pairs in `.agents/notes/` per [schema](.agents/schemas/note-metadata.yaml) and [maintain-notes](.agents/skills/maintain-notes/SKILL.md). Keep MVP Notes `proposed` until merge; never edit frozen bodies. Query via `mise run notes --where status=implemented --json`.

| Task | Skill / authoritative Note |
| --- | --- |
| Proto APIs, AIP, OpenAPI, routing | [api-design](.agents/skills/api-design/SKILL.md) · [API transport & routing](.agents/notes/2026-12-19-api-transport-and-routing.en.md) |
| Defensive review & usability | [defensive-review](.agents/skills/defensive-review/SKILL.md) · [defensive posture](.agents/notes/2026-11-16-defensive-posture.en.md) · [usability](.agents/notes/2026-12-07-framework-usability.en.md) |
| Decision Notes & `docs/` layout | [maintain-notes](.agents/skills/maintain-notes/SKILL.md) · [schema](.agents/schemas/note-metadata.yaml) · [docs boundaries & Docusaurus](.agents/notes/2026-12-20-documentation-docusaurus-site.en.md) |
| Workflows & node execution | [framework](.agents/notes/2026-11-17-mvp-framework.en.md) · [node execution](.agents/notes/2026-11-17-mvp-node-execution.en.md) |
| Plugins, SDK & lifecycle | [trusted plugins](.agents/notes/2026-11-17-mvp-plugins.en.md) |
| Plugin storage, SDK SQLite & host DB | [storage & DAO](.agents/notes/2026-11-17-mvp-storage-dao.en.md) |
| Auth, URI ACL & coordination | [account identity](.agents/notes/2026-11-19-mvp-account-identity.en.md) · [coordination](.agents/notes/2026-11-19-mvp-coordination.en.md) |
| Web UI, Spectrum 2 & review | [MVP Web frontend](.agents/notes/2026-12-11-mvp-web-frontend.en.md) · [Web toolchain & lint](.agents/notes/2026-12-12-web-toolchain-and-lint.en.md) |
| Games library & providers | [MVP Games](.agents/notes/2026-11-23-mvp-games.en.md) |
| Calendar, CalDAV & plugin ledger | [MVP Calendar](.agents/notes/2026-12-12-mvp-calendar.en.md) |
| Gallery (artworks & screenshots) | [MVP Gallery](.agents/notes/2026-12-14-mvp-gallery.en.md) |
| Audio library (OST, voice, drama) | [MVP Audio](.agents/notes/2026-12-14-mvp-audio.en.md) |
| CLI, `[Capability]` & Win7 | [CLI & Win7](.agents/notes/2026-11-23-mvp-win7-cli.en.md) |
| Config, delivery, C# lint & CI | [configuration & portable delivery](.agents/notes/2026-12-19-configuration-and-portable-delivery.en.md) · [C# lint](.agents/notes/2026-11-15-csharp-lint.en.md) · [GitHub CI](.agents/notes/2026-11-16-github-ci.en.md) |
