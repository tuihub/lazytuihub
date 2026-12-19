---
title: Storage & Spaces
description: Choose between PluginDb, UserKv, PluginKv, and PluginDataDirectory, and use isolated migrations, fine-grained read scopes, and idempotency receipts.
sidebar_position: 1
---

All plugins share one workspace SQLite database while `registration.Storage` and `registration.PluginDataDirectory` enforce table prefixes, migration ledgers, and space-level authorization.

## Choosing a Storage Surface

| Surface | Isolation Scope | Best For |
| --- | --- | --- |
| **`Storage.Db` (SQLite)** | Plugin prefix + `account_id` (Space) | Structured entities, indexed queries, joins, and FTS5 search. |
| **`Storage.UserKv`** | Plugin ID + Space | Lightweight per-space state and TTL-expiring run logs. |
| **`Storage.PluginKv`** | Plugin ID only (cross-space) | Node-local API keys, device caches, or space-independent config. |
| **`PluginDataDirectory`** | `<workspace>/plugins/<pluginId>` | Exports, thumbnails, and binary assets (partition subdirectories by `db.CurrentSpace`). |

## Migrations & Transactional Access

Generate all table and index names through `db.Table(...)` / `db.Index(...)` and include `account_id` in primary keys. Register one-time schema steps in `registration.Migrations` (never mutate shipped SQL—append a new step instead) and checksum-tracked views/triggers in `registration.RepeatableMigrations`:

```csharp
var table = db.Table("items");
registration.Migrations.Add(
    MigrationStep.Sql(
        "20261219_01_bookmarks_init",
        $"""
        CREATE TABLE {table} (
            account_id TEXT NOT NULL,
            item_id TEXT NOT NULL,
            title TEXT NOT NULL,
            updated_at TEXT NOT NULL,
            PRIMARY KEY (account_id, item_id)
        );
        """
    )
);
```

Passing collection name, `AccessMode`, and optional `itemId` to `db.Open(...)` or `db.Transaction(...)` validates authorization for the active space before opening a connection:

```csharp
db.Transaction(
    "items",
    AccessMode.Write,
    (connection, transaction) =>
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"""
            INSERT INTO {itemsTable} (account_id, item_id, title, updated_at)
            VALUES ($account, $id, $title, $updated)
            ON CONFLICT(account_id, item_id) DO UPDATE SET title = excluded.title, updated_at = excluded.updated_at
            """;
        cmd.AddValues(("$account", db.CurrentSpace), ("$id", itemId), ("$title", title), ("$updated", nowIso));
        cmd.ExecuteNonQuery();
    },
    itemId: itemId
);
```

### Fine-Grained Read Filtering & Idempotency Receipts

Under multi-user policies that allow a collection while denying individual items, filter list queries with `db.ReadScope` and `json_each`:

```csharp
var scope = db.ReadScope("items");
if (scope.IsEmpty)
    return [];

using var connection = db.OpenScoped();
using var cmd = connection.CreateCommand();
cmd.CommandText = $"""
    SELECT item_id, title, updated_at FROM {itemsTable}
    WHERE account_id = $account
      AND ($allowed IS NULL OR item_id IN (SELECT value FROM json_each($allowed)))
      AND ($excluded IS NULL OR item_id NOT IN (SELECT value FROM json_each($excluded)))
    ORDER BY updated_at DESC
    """;
cmd.AddValues(
    ("$account", db.CurrentSpace),
    ("$allowed", db.ReadableChildrenJson("items")),
    ("$excluded", db.ExcludedChildrenJson("items"))
);
```

For `requestId`-deduplicated writes, check and write receipts inside the same `db.Transaction`:

```csharp
if (!string.IsNullOrEmpty(requestId))
{
    var existing = db.TryReadReceipt(connection, transaction, "items.create", requestId);
    if (existing is not null)
        return LoadById(connection, transaction, existing.ResourceId);
}
// Record receipt after the business INSERT commits in the same transaction
if (!string.IsNullOrEmpty(requestId))
    db.WriteReceipt(connection, transaction, "items.create", requestId, itemId, payloadHash);
```

## KV Retention & Cleanup/Uninstall Hooks

`UserKv` enforces space authorization automatically (probe best-effort logs with `storage.UserKv.Allows(...)`); guard mutating `PluginKv` commands explicitly with `db.Require(...)`. Adding a collection to `registration.Retentions` lets the host sweep expired entries automatically:

```csharp
registration.Retentions.Add("sync_logs");

storage.UserKv.Put(
    "sync_logs",
    $"run:{now.ToUnixTimeMilliseconds()}",
    new SyncLogRecord(now, ImportedCount: 12),
    expiresAt: now.AddDays(7),
    now: now
);
```

When writing files under `PluginDataDirectory`, wire explicit `Cleanup` and `Uninstall` handlers on `registration.Hooks` (see [Lifecycle & Isolation Boundaries](../architecture/lifecycle-and-isolation.md) for retention guarantees):

```csharp
registration.Hooks = new(
    Cleanup: (sp, _) =>
    {
        sp.GetRequiredService<BookmarksStore>().PurgeExports();
        return Task.CompletedTask;
    },
    Uninstall: (_, _) =>
    {
        if (Directory.Exists(registration.PluginDataDirectory))
            Directory.Delete(registration.PluginDataDirectory, recursive: true);
        return Task.CompletedTask;
    }
);
```
