---
title: 存储与空间隔离
description: 在 PluginDb、UserKv、PluginKv 与私有文件目录之间选型，并正确使用迁移轨道、细粒度读过滤与幂等回执。
sidebar_position: 1
---

所有插件共享同一个工作区 SQLite 文件，宿主通过 `registration.Storage` 与 `registration.PluginDataDirectory` 提供表前缀隔离、迁移账本与空间授权核验。

## 存储选型

| 能力 | 隔离范围 | 适用场景 |
| --- | --- | --- |
| **`Storage.Db`（SQLite）** | 插件前缀 + `account_id`（Space） | 结构化领域实体、索引查询、联表与 FTS5 检索。 |
| **`Storage.UserKv`** | 插件 ID + Space | 无需建表的轻量空间状态、带 TTL 的短期运行日志。 |
| **`Storage.PluginKv`** | 仅插件 ID（跨空间共享） | 节点本地 API Key、设备级缓存或与空间无关的配置。 |
| **`PluginDataDirectory`** | `<workspace>/plugins/<pluginId>` | 导出文件、缩略图与二进制附件（建议按 `db.CurrentSpace` 分建子目录）。 |

## 迁移与事务读写

表名与索引名必须经 `db.Table(...)` / `db.Index(...)` 生成，并将 `account_id` 纳入主键。一次性建表加入 `registration.Migrations`（已发布的迁移 SQL 不可修改，演进请追加新步骤）；视图或触发器可使用 `registration.RepeatableMigrations`（校验和变化时自动重跑）：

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

调用 `db.Open(...)` 或 `db.Transaction(...)` 时传入集合名、访问模式与可选 `itemId`，宿主会在打开连接前先核验当前请求空间对该资源的授权：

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

### 细粒度列表过滤与幂等回执

在多用户环境中，策略可能“允许读集合但显式拒绝其中几条”。列表查询应配合 `db.ReadScope` 与 `json_each` 过滤可见行：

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

写接口需要按客户端 `requestId` 去重时，在同一 `db.Transaction` 内使用 `db.TryReadReceipt` / `db.WriteReceipt`：

```csharp
if (!string.IsNullOrEmpty(requestId))
{
    var existing = db.TryReadReceipt(connection, transaction, "items.create", requestId);
    if (existing is not null)
        return LoadById(connection, transaction, existing.ResourceId);
}
// 业务写入完成后记录回执
if (!string.IsNullOrEmpty(requestId))
    db.WriteReceipt(connection, transaction, "items.create", requestId, itemId, payloadHash);
```

## KV 自动过期与清理／卸载钩子

`UserKv` 自动执行空间与权限校验（最佳努力日志可先用 `storage.UserKv.Allows(...)` 试探）；修改节点级 `PluginKv` 前应先调用 `db.Require(...)` 校验调用方写权限。把集合名加入 `registration.Retentions` 后，宿主后台会自动清理到达 `expiresAt` 的记录：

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

若插件在 `PluginDataDirectory` 写入了导出文件或缓存，通过 `registration.Hooks` 挂接显式清理与卸载逻辑（无损启停与卸载边界见 [生命周期与隔离边界](../architecture/lifecycle-and-isolation.md)）：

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
