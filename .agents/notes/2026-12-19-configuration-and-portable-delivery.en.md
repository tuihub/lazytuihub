---
status: implemented
category: repository
---
# Three-layer configuration, .NET toolchain, and portable delivery

English | [中文](2026-12-19-configuration-and-portable-delivery.zh.md)

This Note is the complete successor to [.NET toolchain and release delivery](2026-12-12-dotnet-toolchain-delivery.en.md) (carrying forward [2026-12-12-dotnet-delivery](2026-12-12-dotnet-delivery.en.md), [2026-11-24-dotnet-delivery](2026-11-24-dotnet-delivery.en.md), and the SDK/target-framework supersession of [repository initialization](2026-11-15-repository-initialization.en.md) and [Proto API contract](2026-11-15-protobuf-api-contract.en.md)).

## Runtime and SDK pin

Development and CI use the .NET 10 LTS SDK managed by `mise`. [global.json](../../global.json) is the single source of truth for its exact servicing version in the final `10.0.4xx` feature band (initial pin SDK `10.0.404` / runtime `10.0.15`; Microsoft services .NET 10 through November 14, 2028). [Directory.Build.props](../../Directory.Build.props) sets `net10.0` across `src/`, `plugins/`, and `tests/`, defaulting the compiler to C# 14. The API generator and Docker worker tests use the same runtime family. The retired Avalonia (`net10.0`) and Uno (`net10.0-desktop`) comparison prototypes remain preserved at [Git revision `5949a35`](https://github.com/tuihub/lazytuihub/tree/5949a35). [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [SDK feature band lifecycle](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs#lifecycle)

## Three-layer configuration merging

[LazyTuiHub.Configuration](../../src/LazyTuiHub.Configuration/) owns startup configuration merging for both the host (`LazyTuiHub`) and standalone remote CLI (`LazyTuiHub.Cli`). It removes the legacy `CI_DISTRIBUTION` conditional compilation mode, `--database`, and all ambient environment-variable reads (`AddEnvironmentVariables()`, `ASPNETCORE_*`, `DOTNET_*`, and implicit `appsettings.*.json` via `WebApplication.CreateEmptyBuilder` / `Host.CreateEmptyApplicationBuilder`).

Configuration merges strictly in three layers (later overrides earlier), using **identical key names** between `config.toml` and CLI flags (`--<key>`):

1. **Compile-time injection (lowest)**: Pure key-value defaults generated from MSBuild `<BuildDefaultSetting>` items into `[AssemblyMetadata("LazyTuiHub.Default.<key>", ...)]` via [BuildDefaults.targets](../../src/LazyTuiHub.Configuration/BuildDefaults.targets), with zero `#if` branches in runtime code.
2. **Configuration file (`config.toml`, required and validated)**: Parsed by `Tomlyn.Extensions.Configuration` (`2.0.1`, backed by `Tomlyn`). Its path resolves from CLI `--config` over compile-time `config` default (supporting `{AppDir}` and `{ConfigDir}` path tokens). Startup fails fast with `OptionsValidationException` if no config path is resolved, the file is missing, or TOML parsing fails.
3. **Command-line arguments (highest)**: Parsed via `Microsoft.Extensions.Configuration.CommandLine`, overriding any key in the file or compile-time layer (`config`, `workspace`, `plugin-directory`, `urls`, `worker`, `Access:*`, `Cluster:*`, `Kestrel:*`, `Logging:*`, and plugin settings).

Workspace storage consolidates under a single `workspace` directory setting (resolved to `<workspace>/workspace.db`, alongside `keys/`, `plugins/`, `plugin-data/`, and `catalogs/`). Local development builds inject zero compile-time paths so developer paths never enter binaries; `mise run run` and `mise run run:cli` ensure and pass `--config .local/workspace/config.toml`.

## Self-contained portable delivery and Windows 7 boundary

MVP ships **portable distributions only** (no OS-level installer distribution or per-user OS application-data injection). Development uses the shared `mise` runtime (`mise run run` or `mise run run:cli`). Product releases build self-contained JIT portable packages (`-p:Distribution=portable -p:RequireWebAssets=true`), embedding Web UI assets into host and plugin `.dll` binaries:

```sh
mise -E production run release [rid]
```

Omitting `rid` builds for the current machine; pass a .NET RID such as `win-x64`, `linux-arm64`, or `osx-arm64` for cross-target packages. Outputs live in `.local/release/<rid>/` with a uniform layout across Windows, Linux, and macOS (no mise, Node.js, .NET SDK, or shared runtime is required on the user's machine; no macOS `.app` wrapper, product Swift build, or .NET macOS workload is used; platform signing and notarization are separate distribution steps):

| Package | Directory | Compile-time defaults & runtime role |
| --- | --- | --- |
| Host | `.local/release/<rid>/host/` | Injects `config = "{AppDir}/config.toml"` and `workspace = "{AppDir}/workspace"` and ships a default `config.toml` beside the executable. Default run serves the HTTP API and embedded Web UI; `--cli` runs interactive local commands; `--worker=true` runs headless without mapping the Web UI. Keep the adjacent `plugins/` directory; UI-bearing plugins embed their Web bundles in their `.dll`. |
| Remote CLI | `.local/release/<rid>/cli/` | Injects `config = "{AppDir}/config.toml"` and ships a default `config.toml`. Connects to a remote host over HTTPS via `--endpoint https://SERVER` with no local workspace required. Loads `Client` entry points from its adjacent `plugins/` directory. |

```sh
.local/release/osx-arm64/host/LazyTuiHub --urls http://127.0.0.1:5170
```

Runtime security updates reach users when the maintainer updates the SDK servicing pin in `global.json` and republishes packages. Available RID packages do not by themselves establish end-to-end runtime or browser verification on every platform; see [MVP Web frontend](2026-12-11-mvp-web-frontend.en.md) and [Web toolchain and linting](2026-12-12-web-toolchain-and-lint.en.md).

Windows 7 SP1 x64 uses the ordinary `win-x64` packages as the headless worker and CLI floor. Its verified scope and OS update prerequisites live in [CLI and Windows 7 compatibility](2026-11-23-mvp-win7-cli.en.md) and sit outside Microsoft's OS support matrix.
