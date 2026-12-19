---
status: archived
category: repository
superseded_by:
  - 2026-12-19-configuration-and-portable-delivery.en.md
---
# .NET toolchain and release delivery

English | [中文](2026-12-12-dotnet-toolchain-delivery.zh.md)

This Note is the complete successor to [.NET toolchain and product delivery](2026-12-12-dotnet-delivery.en.md) (carrying forward [2026-11-24-dotnet-delivery](2026-11-24-dotnet-delivery.en.md) and the SDK/target-framework supersession of [repository initialization](2026-11-15-repository-initialization.en.md) and [Proto API contract](2026-11-15-protobuf-api-contract.en.md)).

## Runtime and SDK pin

Development and CI use the .NET 10 LTS SDK managed by `mise`. [global.json](../../global.json) is the single source of truth for its exact servicing version in the final `10.0.4xx` feature band (initial pin SDK `10.0.404` / runtime `10.0.15`; Microsoft services .NET 10 through November 14, 2028). [Directory.Build.props](../../Directory.Build.props) sets `net10.0` across `src/`, `plugins/`, and `tests/`, defaulting the compiler to C# 14. The API generator and Docker worker tests use the same runtime family. The retired Avalonia (`net10.0`) and Uno (`net10.0-desktop`) comparison prototypes remain preserved at [Git revision `5949a35`](https://github.com/tuihub/lazytuihub/tree/5949a35). [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [SDK feature band lifecycle](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs#lifecycle)

## Self-contained release delivery

Development uses the shared `mise` runtime (`mise run run` or `mise run run:cli`). Product releases ship self-contained JIT packages built for the target OS and architecture, embedding Web UI assets into host and plugin `.dll` binaries (`-p:RequireWebAssets=true`):

```sh
mise -E production run release [rid]
```

Omitting `rid` builds for the current machine; pass a .NET RID such as `win-x64`, `linux-arm64`, or `osx-arm64` for cross-target packages. Outputs live in `.local/release/<rid>/` with a uniform layout across Windows, Linux, and macOS (no mise, Node.js, .NET SDK, or shared runtime is required on the user's machine; no macOS `.app` wrapper, product Swift build, or .NET macOS workload is used; platform signing and notarization are separate distribution steps):

| Package | Directory | Runtime role and entry point |
| --- | --- | --- |
| Host | `.local/release/<rid>/host/` | Default run serves the HTTP API and embedded Web UI (open the listening URL in a modern browser); `--cli` runs interactive local commands; `--worker=true` runs as a headless worker node without mapping the Web UI. Keep the adjacent `plugins/` directory; UI-bearing plugins embed their Web bundles in their `.dll`. |
| Remote CLI | `.local/release/<rid>/cli/` | Connects to a remote host over HTTPS via `--endpoint https://SERVER` with no local database required. Loads `Client` entry points from its adjacent `plugins/` directory. |

Runtime security updates reach users when the maintainer updates the SDK servicing pin in `global.json` and republishes packages. Available RID packages do not by themselves establish end-to-end runtime or browser verification on every platform; see [MVP Web frontend](2026-12-11-mvp-web-frontend.en.md) and [Web toolchain and linting](2026-12-12-web-toolchain-and-lint.en.md).

## Workspace database path and Windows 7 boundary

Local builds and locally published Release packages require an explicit `--database <file>` argument or `database` environment variable to open a workspace (`mise run run` and `mise run run:cli` supply `.local/workspace/workspace.db`; keep developer paths out of binaries and packages):

```sh
.local/release/osx-arm64/host/LazyTuiHub --database "$PWD/.local/workspace/workspace.db" --urls http://127.0.0.1:5170
```

Application-managed files (such as `keys/` and default plugin data paths) follow the selected workspace directory unless explicitly overridden. Only Release packages published by GitHub Actions CI may default to the platform's per-user application-data directory (chosen at publish time).

Windows 7 SP1 x64 uses the ordinary `win-x64` packages as the headless worker and CLI floor. Its verified scope and OS update prerequisites live in [CLI and Windows 7 compatibility](2026-11-23-mvp-win7-cli.en.md) and sit outside Microsoft's OS support matrix.
