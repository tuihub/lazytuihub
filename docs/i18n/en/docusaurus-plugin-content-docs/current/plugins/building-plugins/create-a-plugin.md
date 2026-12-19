---
title: Create & Run a Plugin
description: Create a minimal .NET 10 plugin project, configure SDK metadata, stage it into a host plugin directory, and verify activation via CLI and HTTP.
sidebar_position: 1
---

This guide covers the shortest path from an empty class library to a running LazyTuiHub plugin.

## 1. Create the Project File

Create a `net10.0` library named `LazyTuiHub.Plugin.Acme.Hello.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <PluginId>lazytuihub.plugin.acme.hello</PluginId>
    <Title>Acme Hello</Title>
    <PluginVersion>1.0.0</PluginVersion>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EnableDynamicLoading>true</EnableDynamicLoading>
  </PropertyGroup>

  <ItemGroup>
    <PluginEntryPoint Include="Server" Type="$(RootNamespace).HelloPlugin" />
  </ItemGroup>

  <ItemGroup>
    <!-- Standalone external project: reference the LazyTuiHub.Sdk NuGet package -->
    <PackageReference Include="LazyTuiHub.Sdk" Version="1.0.0" />
    <!-- Against a LazyTuiHub source checkout, you may instead use:
    <ProjectReference Include="<lazytuihub-repo>/src/LazyTuiHub.Sdk/LazyTuiHub.Sdk.csproj" />
    -->
  </ItemGroup>
</Project>
```

At build time, `LazyTuiHub.Sdk` automatically generates and embeds `LazyTuiHub.plugin.json` (no hand-authored manifest), emits the `PluginProject.Id` constant, and embeds `web/dist/` if present. `<EnableDynamicLoading>true</EnableDynamicLoading>` ensures `.deps.json` is emitted for resolving private dependencies.

## 2. Implement the Entry Point

The entry class may be `internal` as long as it has a parameterless constructor:

```csharp
using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Plugin.Acme.Hello;

internal sealed class HelloPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        registration.AddCapabilities<HelloOperations>("hello");
        registration.MapEndpoints = endpoints =>
        {
            endpoints.MapGet("/ping", () => Results.Ok(new { plugin = PluginProject.Id, status = "ready" }));
        };
    }
}

internal sealed class HelloOperations
{
    [Capability("Return a greeting from the hello plugin")]
    public object Greet(string name = "world") => new { message = $"Hello, {name}!" };
}
```

> **Tip**: Inside `Configure`, read persisted plugin JSON settings via `registration.Settings` and host flags or environment variables (such as `worker`) via `registration.Configuration`.

## 3. Stage & Verify

Build the assembly and place it under a folder matching `PluginId` inside the host's `plugins/` directory (next to `LazyTuiHub`, or passed via `--plugin-directory`):

```text
plugins/
├── plugins.json
└── lazytuihub.plugin.acme.hello/
    ├── LazyTuiHub.Plugin.Acme.Hello.dll
    └── LazyTuiHub.Plugin.Acme.Hello.deps.json
```

Append an entry to `plugins/plugins.json`:

```json
{
  "id": "lazytuihub.plugin.acme.hello",
  "assembly": "LazyTuiHub.Plugin.Acme.Hello.dll",
  "required": false
}
```

Verify discovery, CLI invocation, and HTTP routing against a scratch `--database`:

```sh
dotnet build -c Release

# Confirm discovery and "active" status
LazyTuiHub --database ./dev.db --plugin-directory ./plugins --cli --command plugins --action list

# Invoke the registered [Capability] action
LazyTuiHub --database ./dev.db --plugin-directory ./plugins --cli --command hello --action greet --name LazyTuiHub

# Start the host (default http://127.0.0.1:5170) and query the plugin route
LazyTuiHub --database ./dev.db --plugin-directory ./plugins
curl http://127.0.0.1:5170/api/plugins/lazytuihub.plugin.acme.hello/ping
```
