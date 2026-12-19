---
title: Core Contracts & Advanced Reference
description: On-demand lookup for four-quadrant URLs, process modes, fine-grained read scopes, idempotency receipts, signed media tickets, remote CLI, and PluginMountContext.
---

This reference collects advanced contracts and lookup tables intentionally kept out of the progressive tutorial so you can consult them on demand.

## Four-Quadrant URLs and Process Modes

### Four-Quadrant URL Namespaces

| Quadrant | URL Namespace | Host Guarantees |
| --- | --- | --- |
| Host Frontend | `/`, `/assets/*`, `/open`, `/nodes`, `/workflows`, `/operations`, `/settings` | Host SPA; `/open?uri=...` bridges `lazytuihub://...` deep-links. |
| Host Backend API | `/api/v1/*`, `/api/v1/events` | Host control plane, session APIs, and live SSE event stream. |
| Plugin Frontend | `/plugins/{pluginId}/{pageId}/*`, `/plugins/{pluginId}/assets/*` | `"assets"` is reserved as a page ID and rejected at startup; inactive plugins return `404`. |
| Plugin Backend API | `/api/plugins/{pluginId}/*` | Protocol-unrestricted for third-party plugins; inherits HTTPS, `Access:Enabled=true` auth, `Cache-Control: no-store`, `X-LazyTuiHub-Space`, and inactive `404`. |

### Process Modes and Remote CLI Clients (`IPluginFrontend`)

| Process Mode | Loaded Entry Points | Behavior |
| --- | --- | --- |
| Primary Server / Web Host | `Server` | Loads services, HTTP routes, workflow nodes, background tasks, and embedded Web UI |
| Headless Worker (`--worker=true`) | `Server` | Loads the same DLL to execute workflow nodes without hosting Web UI |
| Local CLI | `Server` and `Client` | Executes `[Capability]` actions directly in-process |
| Remote CLI (`--endpoint`) | `Client` | Calls a remote host via the host-injected authenticated `HttpClient` |

To support remote CLI invocations (`--endpoint https://...`), add `<PluginEntryPoint Include="Client" Type="..." />` to your `.csproj` and implement `IPluginFrontend`:

```csharp
using LazyTuiHub.Sdk;

internal sealed class DailyJournalClient : IPluginFrontend
{
    public void Configure(PluginServices registration) =>
        registration.AddCapabilities<RemoteDailyJournalOperations>("daily-journal");
}
```

## Resource URIs, Fine-Grained Read Scopes, and Idempotency Receipts

### Compact RFC 3986 Resource URI Grammar

```text
lazytuihub://<space>/<pluginKey>[/<subpath...>]
```

- **`<space>`**: `1..63`-character lowercase ASCII DNS label (`a-z`, `0-9`, internal `-`); `"core"` and `"system"` are reserved by the host.
- **`<pluginKey>`**: The plugin ID with `"lazytuihub.plugin."` stripped (for example, `examples.daily-journal`).
- **`<subpath...>`**: Third-party plugins may use any canonical RFC 3986 subpath under their own `<pluginKey>` (up to `2048` characters total, without `?query` or `#fragment`); official plugins follow Google AIP-122 plural collections (see the [HTTP API Reference](../../api/index.md)).
- **Prefix isolation**: `Pages.RequiredReadResource`, `FilesystemBrowsePermissions`, and workflow node `DataAccess` must reference the declaring plugin's own `PluginId`; cross-plugin prefixes fail startup validation.

### Fine-Grained Collection Read Filtering (`CollectionReadScope`)

When authorization policies combine space-wide read grants with item-level explicit denies (or selective allowlists), filter list and FTS5 queries with `db.ReadScope`, `db.ReadableChildrenJson`, and `db.ExcludedChildrenJson`:

```csharp
public IReadOnlyList<JournalEntry> ListVisible()
{
    var scope = db.ReadScope(EntriesCollection);
    if (scope.IsEmpty)
        return [];

    using var connection = db.OpenScoped();
    using var command = connection.CreateCommand();
    command.CommandText = $"""
        SELECT entry_date, title, summary, model, used_llm, activities_json, updated_at
        FROM {entriesTable}
        WHERE account_id = $account
          AND ($allowed IS NULL OR entry_date IN (SELECT value FROM json_each($allowed)))
          AND ($excluded IS NULL OR entry_date NOT IN (SELECT value FROM json_each($excluded)))
        ORDER BY entry_date DESC
        """;
    command.AddValues(
        ("$account", db.CurrentSpace),
        ("$allowed", db.ReadableChildrenJson(EntriesCollection)),
        ("$excluded", db.ExcludedChildrenJson(EntriesCollection))
    );
    return ReadEntries(command);
}
```

Pass the same `scope` into `SqliteFtsIndex.Search` (quoting the phrase to handle hyphens safely):

```csharp
var ftsQuery = "\"" + trimmed.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"*";
var matchedDates = db.Fts("entries_search")
    .Search(ftsQuery, db.CurrentSpace, scope.IncludedIds, scope.ExcludedIds);
```

### Transactional Idempotency Receipts

For write endpoints that deduplicate client retries by `requestId`, use `db.TryReadReceipt` and `db.WriteReceipt` inside `db.Transaction(...)`:

```csharp
if (!string.IsNullOrEmpty(requestId))
{
    var existing = db.TryReadReceipt(connection, transaction, "entries.create", requestId);
    if (existing is not null)
        return LoadById(connection, transaction, existing.ResourceId);
}
// After inserting/updating business rows, record the receipt in the same transaction
if (!string.IsNullOrEmpty(requestId))
    db.WriteReceipt(connection, transaction, "entries.create", requestId, id, payloadHash);
```

## Signed Media Tickets and Structured HTTP Errors

Native browser `<img src="...">` and `<audio src="...">` elements cannot attach `Authorization: Bearer` headers. Under `Access:Enabled=true`, inject `IMediaTicketService` to sign short-lived `?ticket=` query parameters for read-only media URLs; the host re-evaluates the active `IPermissionProvider` on every request (including `206 Partial Content` range seeks):

```csharp
string BuildThumbnailUrl(string itemId, string assetId, PluginDb db, IMediaTicketService? tickets)
{
    var rawPath = $"/api/plugins/{PluginProject.Id}/media/thumbnails/{Uri.EscapeDataString(assetId)}";
    return tickets is null
        ? rawPath
        : tickets.SignPath(rawPath, db.ResourceUriFor("items", itemId));
}

registration.MapEndpoints = endpoints =>
{
    endpoints.MapGet(
        "/media/thumbnails/{assetId}",
        (string assetId, MyMediaStore store, PluginDb db) =>
        {
            var file = store.ResolveThumbnail(assetId);
            if (file is null || !db.Allows("items", AccessMode.Read, file.ItemId))
                return Results.NotFound();
            return Results.File(file.FullPath, "image/jpeg", enableRangeProcessing: true);
        }
    );
};
```

When error responses return standard `google.rpc.Status` + `ErrorInfo` (`reason`, `domain`, `metadata`), `context.api.fetchJson` automatically rejects with a structured `PluginApiError` exposing those fields.

## Frontend Mount Context and Bundling Reference

### Complete `PluginMountContext` Reference

| Member | Purpose & Isolation Rules |
| --- | --- |
| `pluginId`, `pageId`, `session`, `accessEnabled`, `activePluginIds`, `reducedMotion` | Live readonly getters; `session` exposes `username`, `space`, `expiresAt`, and compiled `grants` |
| `signal` | Aborts automatically on unmount, space switch, or sign-out; linked into `context.api` |
| `api` | `fetch` / `fetchJson<T>`; relative paths resolve under `/api/plugins/{pluginId}/`, leading `/` resolves against host origin |
| `navigation` | Two-way sub-routing scoped under `/plugins/{pluginId}/{pageId}` (`path`, `searchParams`, `navigate`, `subscribe`) |
| `storage` | Cluster- and plugin-prefixed key-value store (never read/write `window.localStorage` directly) |
| `theme`, `locale` | Live `SubscribableValue` handles (`'light' \| 'dark'`, `'en-US' \| 'zh-CN'`) |
| `shortcuts` | Foreground-scoped shortcuts suppressed automatically in inputs, IME composition, and host modals |
| `events` | Live SSE stream pre-filtered to the current `pluginId` |
| `media` | Host-owned persistent `<audio>` queue controller with `[startSec, endSec)` chapters and progress callbacks |
| `notify`, `browseDirectory`, `setPageBadge`, `openResource` | Host toasts, server directory picker (requires declaring your own resource in `FilesystemBrowsePermissions`), sidebar badge, and `lazytuihub://` navigation |

### Standalone Vite Library Config and Notes

Out-of-tree plugins only need a single-entry ESM build (`web/dist/index.js` + optional `web/dist/style.css`):

```js
import { resolve } from 'node:path';
import { defineConfig } from 'vite';

export default defineConfig({
  build: {
    outDir: 'dist',
    emptyOutDir: true,
    cssCodeSplit: false,
    lib: {
      entry: resolve(process.cwd(), 'src/index.ts'),
      formats: ['es'],
      fileName: () => 'index.js',
      cssFileName: 'style',
    },
  },
});
```

- If you use React, Vue, or stateful stores (TanStack Query, Zustand, Pinia), create fresh instances inside `mount()` and dispose them in `unmount()` instead of caching cross-session state at module scope.
- When calling official plugin Proto3 HTTP endpoints, remember that canonical Proto3 JSON omits default/zero values (`false`, `0`, `""`, `[]`, `{}`), so normalize defaults in your response parser.
