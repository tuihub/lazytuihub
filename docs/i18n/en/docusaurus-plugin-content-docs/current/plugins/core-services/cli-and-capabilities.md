---
title: CLI Capabilities & Remote Clients
description: Declare operations once for Local CLI and the Web Developer Inspector using AddCapabilities and [Capability], and optionally add a remote CLI client entry.
sidebar_position: 4
---

Operations registered via `registration.AddCapabilities<T>(groupName)` are automatically exposed in both **Local CLI** and the **Web Developer Inspector**, with PascalCase methods and parameters mapped to kebab-case flags (`ConfigureToken` → `--action configure-token`).

## Secret Inputs & Destructive Confirmations

Two built-in safeguards apply across both CLI and Web:

- **`SecretInput`**: Suppresses echo in CLI and renders a non-persisted password input in Web Developer Mode.
- **`DataLossNotice`**: Requires explicit confirmation before running destructive operations.

```csharp
registration.AddCapabilities<BookmarksOperations>("bookmarks");

internal sealed class BookmarksOperations(BookmarksStore store)
{
    [Capability("Configure the node-local API token")]
    public object ConfigureToken(SecretInput token)
    {
        store.SaveApiToken(token.Read());
        return new { configured = true };
    }

    [Capability(
        "Delete exported files for the current data space",
        DataLossNotice = "Deletes exported files on disk; SQLite records remain intact."
    )]
    public object PurgeExports() => new { deleted = store.PurgeExports() };
}
```

## When to Add a Remote CLI Entry (`IPluginFrontend`)

A `Server` entry point already covers Local CLI and Web Developer Mode. Add `<PluginEntryPoint Include="Client" ... />` and implement `IPluginFrontend` only if users should invoke your plugin from the standalone DB-less `LazyTuiHub.Cli --endpoint https://...` client:

```csharp
internal sealed class BookmarksClient : IPluginFrontend
{
    public void Configure(PluginServices registration) =>
        registration.AddCapabilities<RemoteBookmarksOperations>("bookmarks");
}
```
