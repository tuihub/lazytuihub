# Publish LazyTuiHub

English | [中文](release.zh.md)

Use `mise run run:desktop` or `mise run run:cli` for development. The following task builds both distributable packages for the current machine.

```sh
mise -E production run release
```

Pass a .NET runtime identifier to target another OS or architecture, for example `mise -E production run release win-x64`, `mise -E production run release linux-arm64` or `mise -E production run release osx-arm64`. Distribute the complete package from `.local/release/<rid>/`. Each package includes its own JIT runtime. Users can run it without installing mise, the .NET SDK or a shared .NET runtime.

A locally built desktop opens the connection page when no workspace is selected. Choose a file there, pass `--database <file>` or set the `database` environment variable to open a local workspace. Local CLI/server modes still require an explicit path. A remote client uses `--endpoint` and needs no local database. Only a Release package published by GitHub Actions can default to the platform’s per-user application-data directory. The choice is made when publishing.

From the checkout, this command opens the locally published macOS app with the development workspace.

```sh
open -n .local/release/osx-arm64/LazyTuiHub.app --args --desktop --database "$PWD/.local/workspace/workspace.db"
```

| Package | Entry point |
| --- | --- |
| Windows and Linux host | Run the executable in `host/` for the server or with `--cli` for interactive commands. Use `--desktop` for the Avalonia GUI. Keep the adjacent `plugins/` directory. |
| macOS host | Open the app to choose a connection, or use the command above to select a local workspace explicitly. Run `LazyTuiHub.app/Contents/MacOS/LazyTuiHub --cli --database <file>` for local commands. The release task wraps the self-contained Avalonia host and its plugins in an `.app` directory with `Info.plist`. No product Swift build or .NET macOS workload is required. Developer ID signing and notarization are separate distribution steps. |
| Remote CLI | Run the executable in `cli/` with `--endpoint https://SERVER`. Keep its adjacent plugins/ directory. The CLI loads the Client and ClientCli entry points. The remote host runs the backend. |

The available entry points do not establish that every RID has passed desktop interaction and packaging review. Consult the [desktop guide](desktop-mvp.en.md) for the current verification boundaries.

A runtime security update reaches users when the maintainer republishes the packages with the updated SDK. See the [delivery decision](../../.agents/notes/2026-11-24-dotnet-delivery.en.md) and the [Windows 7 prerequisites](../../.agents/notes/2026-11-23-mvp-win7-cli.en.md).
