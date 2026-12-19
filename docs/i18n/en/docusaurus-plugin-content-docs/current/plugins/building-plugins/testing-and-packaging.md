---
title: Testing, Packaging & Diagnostics
description: Run end-to-end host integration tests, package private managed dependencies, and diagnose plugin activation failures.
sidebar_position: 4
---

## Integration Testing Strategy

Use plain unit tests for parsers and error classification, and run real host integration tests for startup wiring, migrations, space isolation, and route boundaries:

1. Stage a scratch `--database` and `plugins/` directory containing your compiled DLL and an updated `plugins.json`.
2. Boot the host on an ephemeral port (`--urls=http://127.0.0.1:0`) and back external APIs with a local HTTP stub server so tests stay offline and deterministic.
3. Assert `X-LazyTuiHub-Space` isolation, inactive `404` gating for routes and static assets, and lossless re-enable recovery.

See `tests/LazyTuiHub.Tests/Plugins/DailyJournalExampleTests.cs` in the repository for a full working template.

## Packaging Private Managed Dependencies

The host supplies the .NET runtime, ASP.NET Core, `LazyTuiHub.*` public contracts, and active peer assemblies. When your plugin relies on third-party managed NuGet libraries:

1. Keep `<EnableDynamicLoading>true</EnableDynamicLoading>` in your `.csproj`.
2. Ship your entry DLL, `.deps.json`, and private third-party DLLs inside `plugins/<pluginId>/` (**omit** `LazyTuiHub.*` and sibling plugin DLLs).
3. The host resolves private dependencies via `AssemblyDependencyResolver` using `.deps.json`.

## Diagnosing Activation Issues

Whenever a plugin fails to appear or returns `404`, query its diagnostic state via Local CLI (or Web *Settings -> Plugins*):

```sh
LazyTuiHub --database ./workspace.db --plugin-directory ./plugins --cli --command plugins --action list
```

- **Absent from catalog**: Check exact case-sensitive matches across the folder name, `PluginId`, and `plugins/plugins.json`.
- **`blocked`**: A `Requires` peer is inactive, or an installed peer falls outside `PluginVersionRange`.
- **`failed`**: Inspect the reported exception—most commonly a startup anti-collision rejection, a migration checksum conflict from editing an already-applied `MigrationStep` (append a new step instead), or building the DLL before generating `web/dist/index.js`.
