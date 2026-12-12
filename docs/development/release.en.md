# Publish LazyTuiHub

English | [中文](release.zh.md)

Use `mise run run` (host server with embedded Web UI) or `mise run run:cli` for development. The following task builds the Web frontend bundles, embeds them into the host and plugin DLLs (`-p:RequireWebAssets=true`), and publishes both distributable packages for the current machine.

```sh
mise -E production run release
```

Pass a .NET runtime identifier to target another OS or architecture, for example `mise -E production run release win-x64`, `mise -E production run release linux-arm64`, or `mise -E production run release osx-arm64`. Distribute the complete package from `.local/release/<rid>/`. Each package includes its own JIT runtime and embedded Web UI assets; users can run it without installing mise, Node.js, the .NET SDK, or a shared .NET runtime.

Local builds and local Release packages require an explicit `--database <file>` argument or `database` environment variable to open a local workspace. A remote CLI uses `--endpoint` and needs no local database. Only a Release package published by GitHub Actions can default to the platform’s per-user application-data directory. The choice is made when publishing.

From the checkout, this command starts the locally published host and embedded Web UI against the development workspace:

```sh
.local/release/osx-arm64/host/LazyTuiHub --database "$PWD/.local/workspace/workspace.db" --urls http://127.0.0.1:5170
```

| Package | Entry point |
| --- | --- |
| Host (`host/` on Windows, Linux, and macOS) | Run the executable in `host/` to serve the HTTP API and embedded Web UI (open the listening URL in a modern browser), pass `--cli` for interactive local commands, or pass `--worker=true` to run as a headless worker node without mapping the Web UI. Keep the adjacent `plugins/` directory; each UI-bearing plugin embeds its own Web assets in its `.dll`. No macOS `.app` wrapper, product Swift build, or .NET macOS workload is required; platform signing and notarization are separate distribution steps. |
| Remote CLI (`cli/`) | Run the executable in `cli/` with `--endpoint https://SERVER`. Keep its adjacent `plugins/` directory. The CLI loads the `Client` and `ClientCli` entry points; the remote host runs the backend. |

Available entry points do not establish that every RID has passed end-to-end runtime and browser review. Consult the [Web workspace guide](desktop-mvp.en.md) and [UI verification guide](desktop-ui-review.en.md) for current verification boundaries.

A runtime security update reaches users when the maintainer republishes the packages with the updated SDK. See the [delivery decision](../../.agents/notes/2026-11-24-dotnet-delivery.en.md), the [Web UI tooling Note](../../.agents/notes/2026-12-11-web-ui-tooling.en.md), and the [Windows 7 prerequisites](../../.agents/notes/2026-11-23-mvp-win7-cli.en.md).
