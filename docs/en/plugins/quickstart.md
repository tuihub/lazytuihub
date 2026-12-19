---
title: "Step 1: Your First Plugin"
description: Create a minimal DailyJournal skeleton in ~30 lines of C#, expose one CLI command and one HTTP route, and load it locally.
---

In this first step we skip databases, remote APIs, and UI. We will build the smallest possible **Daily Journal** plugin, load it into a local workspace, and confirm that both its CLI command and HTTP endpoint respond.

## Create the Plugin Project

Every plugin is a standalone .NET 10 class library. Start with `LazyTuiHub.Plugin.Examples.DailyJournal.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <PluginId>lazytuihub.plugin.examples.daily-journal</PluginId>
    <Title>Daily Journal</Title>
    <PluginVersion>1.0.0</PluginVersion>
    <ImplicitUsings>enable</ImplicitUsings>
    <EnableDynamicLoading>true</EnableDynamicLoading>
  </PropertyGroup>
  <ItemGroup>
    <PluginEntryPoint Include="Server" Type="$(RootNamespace).DailyJournalPlugin" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/LazyTuiHub.Sdk/LazyTuiHub.Sdk.csproj" />
  </ItemGroup>
</Project>
```

Only three pieces matter right now:

- **`PluginId`**: Lowercase dot-separated name `lazytuihub.plugin.<publisher>.<name>` (here `lazytuihub.plugin.examples.daily-journal`).
- **`PluginEntryPoint`**: Tells the host to instantiate `DailyJournalPlugin` as the server entry point (it may be `internal` and only needs a parameterless constructor).
- **`LazyTuiHub.Sdk`**: Automatically embeds the plugin manifest into the compiled DLL and generates the `PluginProject.Id` constant for your code.

## Write the Entry Point, First Command, and HTTP Route

Next, create a minimal `DailyJournalPlugin.cs` and `DailyJournalOperations.cs`. Nothing is persisted yet—we simply return a placeholder entry for today so we can verify the end-to-end wiring first:

```csharp
using System.Globalization;
using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed class DailyJournalPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        registration.AddCapabilities<DailyJournalOperations>("daily-journal");

        registration.MapEndpoints = endpoints =>
        {
            endpoints.MapGet(
                "/entries",
                () => Results.Ok(new { entries = Array.Empty<object>(), status = "ready" })
            );
        };
    }
}

internal sealed class DailyJournalOperations
{
    [Capability("Generate or refresh a daily journal entry (YYYY-MM-DD, defaults to today UTC)")]
    public object Generate(string? date = null)
    {
        var day = string.IsNullOrWhiteSpace(date)
            ? DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : date.Trim();
        return new
        {
            date = day,
            title = $"Daily Journal — {day}",
            summary = $"Preview journal entry for {day}.",
        };
    }
}
```

Those two registrations already wire up two major host integrations for free:

- **`AddCapabilities<DailyJournalOperations>("daily-journal")`**: Every public method marked `[Capability]` automatically becomes both a CLI command (`--command daily-journal --action generate`) and a form in the Web Developer Mode inspector.
- **`MapEndpoints`**: Your `/entries` route is automatically mounted at `/api/plugins/lazytuihub.plugin.examples.daily-journal/entries`. The host handles inactive `404` responses, authentication, and request context binding without custom middleware.

## Load and Test Locally

After building the project, create a subfolder matching `PluginId` inside the host's plugin directory (`plugins/` beside the binary, or any folder passed via `--plugin-directory`) and place the compiled DLL inside:

```text
plugins/
├── plugins.json
└── lazytuihub.plugin.examples.daily-journal/
    └── LazyTuiHub.Plugin.Examples.DailyJournal.dll
```

Append one entry to `plugins/plugins.json`:

```json
{
  "id": "lazytuihub.plugin.examples.daily-journal",
  "assembly": "LazyTuiHub.Plugin.Examples.DailyJournal.dll",
  "required": false
}
```

Verify discovery, run your command via CLI, and call the HTTP route:

```sh
# 1. Confirm the plugin was discovered and activated ("active")
mise run run:cli -- --plugin-directory /path/to/plugins --command plugins --action list

# 2. Invoke your [Capability] command and inspect the preview output
mise run run:cli -- --plugin-directory /path/to/plugins --command daily-journal --action generate

# 3. After starting the host, call the plugin's HTTP endpoint
curl http://127.0.0.1:5170/api/plugins/lazytuihub.plugin.examples.daily-journal/entries
```

If a manifest entry is wrong or startup fails, the host does not crash—it marks the plugin `blocked` or `failed` and reports the exact reason in `plugins list` and **Settings -> Plugins**.

## Next Step

The plugin runs, but generated previews disappear immediately. Continue to [Step 2: Saving Journal Data](./storage-and-spaces.md) to persist entries in SQLite and export Markdown files.
