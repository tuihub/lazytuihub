---
title: 第二步：保存日记数据
description: 为 DailyJournal 加入独立 SQLite 迁移、事务读写、数据空间隔离、Markdown 文件导出与键值存储。
---

上一步我们的 `DailyJournal` 只返回临时预览。现在来创建 `DailyJournalStore`，让每一篇日记真正保存到工作区 SQLite，按数据空间自动隔离，并在磁盘上导出一份可读的 Markdown 文件。

## 用独立迁移创建日记表

LazyTuiHub 中所有插件共享同一个工作区 SQLite 文件，但每个插件拥有**独立的表前缀与迁移轨道**，不会互相冲突：

- 用 `db.Table("entries")` 和 `db.Index("entries", "by_space_updated")` 生成带插件前缀的真实表名和索引名；
- 把一次性建表 SQL 包装成 `MigrationStep.Sql(...)`，在 `Configure` 中加入 `registration.Migrations`。宿主启动时会自动按顺序执行尚未应用的迁移。

```csharp
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed class DailyJournalStore
{
    public const string EntriesCollection = "entries";

    public static MigrationStep InitialMigration(PluginDb db)
    {
        var table = db.Table(EntriesCollection);
        var updatedIndex = db.Index(EntriesCollection, "by_space_updated");
        return MigrationStep.Sql(
            "20261219_01_daily_journal",
            $"""
            CREATE TABLE {table} (
                account_id TEXT NOT NULL,
                entry_date TEXT NOT NULL,
                title TEXT NOT NULL,
                summary TEXT NOT NULL,
                model TEXT NOT NULL,
                used_llm INTEGER NOT NULL,
                activities_json TEXT NOT NULL,
                updated_at TEXT NOT NULL,
                PRIMARY KEY (account_id, entry_date)
            );
            CREATE INDEX {updatedIndex} ON {table}(account_id, updated_at DESC);
            """
        );
    }
}
```

注意主键中的 `account_id`：LazyTuiHub 允许一个工作区拥有多个彼此隔离的 **数据空间（Space）**（默认名为 `"local"`）。你不需要自己识别用户或角色，读写时直接按 `db.CurrentSpace` 过滤即可自动隔离不同空间的数据。

## 在事务中读写数据

写入日记时调用 `db.Transaction(EntriesCollection, AccessMode.Write, ..., itemId: draft.Date)`；读取单篇日记时调用 `db.Open(EntriesCollection, AccessMode.Read, normalized)`。传入集合名和访问模式后，宿主会在打开连接或开启事务前自动完成当前请求空间的权限核验：

```csharp
public JournalEntry Save(SummarizedJournalDraft draft)
{
    var space = db.CurrentSpace;
    var updatedAt = DateTimeOffset.UtcNow;

    db.Transaction(
        EntriesCollection,
        AccessMode.Write,
        (connection, transaction) =>
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"""
                INSERT INTO {entriesTable} (
                    account_id, entry_date, title, summary, model, used_llm, activities_json, updated_at
                )
                VALUES ($account, $date, $title, $summary, $model, $usedLlm, $activities, $updated)
                ON CONFLICT(account_id, entry_date) DO UPDATE SET
                    title = excluded.title,
                    summary = excluded.summary,
                    model = excluded.model,
                    used_llm = excluded.used_llm,
                    activities_json = excluded.activities_json,
                    updated_at = excluded.updated_at
                """;
            command.AddValues(
                ("$account", space),
                ("$date", draft.Date),
                ("$title", draft.Title),
                ("$summary", draft.Summary),
                ("$model", draft.Model),
                ("$usedLlm", draft.UsedLlm ? 1 : 0),
                ("$activities", activitiesJson),
                ("$updated", updatedAt.ToString("O", CultureInfo.InvariantCulture))
            );
            command.ExecuteNonQuery();
        },
        itemId: draft.Date
    );

    var entry = new JournalEntry(
        draft.Date,
        draft.Title,
        draft.Summary,
        draft.Model,
        draft.UsedLlm,
        draft.Activities,
        updatedAt,
        db.ResourceUriFor(EntriesCollection, draft.Date)
    );
    ExportMarkdown(space, entry);
    return entry;
}
```

现在可以把 `DailyJournalStore` 注册到 `Configure` 的 `registration.Services` 中，并让 HTTP 路由返回真实数据：

```csharp
registration.Migrations.Add(DailyJournalStore.InitialMigration(registration.Storage.Db));
registration.Services.AddSingleton(_ => new DailyJournalStore(
    registration.Storage,
    registration.Configuration,
    options,
    registration.PluginDataDirectory
));

registration.MapEndpoints = endpoints =>
{
    endpoints.MapGet("/entries", (DailyJournalStore store) => Results.Ok(new { entries = store.ListVisible() }));
    endpoints.MapGet(
        "/entries/{date}",
        (string date, DailyJournalStore store) =>
        {
            var entry = store.GetVisible(date);
            return entry is null ? Results.NotFound() : Results.Ok(entry);
        }
    );
};
```

> 若未来需要在多用户环境中支持“对集合内特定几条记录单独拒绝读取”的细粒度授权，列表查询可配合 `db.ReadScope(EntriesCollection)` 过滤；具体 SQL 模板见 [核心契约与进阶参考](./reference.md)。

## 导出 Markdown 文件与清理钩子

除了数据库，日记用户通常也希望在磁盘上直接打开 `.md` 文件。宿主为每个插件分配了私有目录 `registration.PluginDataDirectory`（位于 `<workspace>/plugins/<pluginId>`），直接按当前空间分目录写入即可：

```csharp
private void ExportMarkdown(string space, JournalEntry entry)
{
    var spaceDir = Path.Combine(dataDirectory, space);
    Directory.CreateDirectory(spaceDir);
    var path = Path.Combine(spaceDir, $"{entry.Date}.md");
    File.WriteAllText(path, $"# {entry.Title}\n\n{entry.Summary}\n", new UTF8Encoding(false));
}
```

同时，在 `Configure` 中挂上生命周期钩子，并添加一个带 `DataLossNotice` 风险提示的清理命令：

```csharp
registration.Hooks = new(
    Cleanup: (services, _) =>
    {
        services.GetRequiredService<DailyJournalStore>().PurgeExports();
        return Task.CompletedTask;
    },
    Uninstall: (services, _) =>
    {
        services.GetRequiredService<DailyJournalStore>().DeleteDataDirectory();
        return Task.CompletedTask;
    }
);
```

停用插件**永远不会**删除数据。只有用户显式执行清理（`Cleanup`）时才会清空可重新生成的 `.md` 导出文件；只有显式卸载（`Uninstall`）时才会删除文件目录，随后由宿主自动清空该插件在 SQLite 中的全部表和记录。

## 用内置键值存储保存配置与短期日志

并非所有状态都需要手写建表 SQL。`registration.Storage` 还附带两种开箱即用的 JSON 键值存储，正好对应 `DailyJournal` 的两类轻量数据：

- **`PluginKv`（节点本地、跨空间共享）**：用来保存当前节点上的 OpenRouter API Key 与模型覆写（我们在第四步配置它）。
- **`UserKv`（按空间隔离、支持过期清理）**：每次生成日记后记一条 7 天过期的 `llm_logs` 日志；只需在 `Configure` 里把集合名加入 `registration.Retentions`，宿主后台就会定期自动回收过期记录。

```csharp
// 在 Configure 中注册自动过期清理集合
registration.Retentions.Add(DailyJournalStore.LogsCollection);

// 写入 7 天后自动过期的运行日志
storage.UserKv.Put(
    LogsCollection,
    $"{draft.Date}:{now.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)}",
    new JournalLlmLog(draft.Date, draft.Model, draft.UsedLlm, draft.Activities.Count, now),
    expiresAt: now.Add(TimeSpan.FromDays(7)),
    now: now
);
```

## 下一步

现在日记已经能够安全落盘并按空间隔离，但里面还没有真实内容。接下来进入 [第三步：汇总其他插件的今日动态](./peer-plugins.md)，从官方 `Calendar` 与 `Articles` 插件读取当天的日程和文章。
