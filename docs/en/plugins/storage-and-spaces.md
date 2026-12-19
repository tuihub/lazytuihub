---
title: "Step 2: Saving Journal Data"
description: Add SQLite migrations, transactional reads and writes, data-space isolation, Markdown exports, and built-in KV storage to DailyJournal.
---

In Step 1 our plugin only returned an in-memory preview. Now let's build `DailyJournalStore` so every journal entry is stored in SQLite, isolated automatically by data space, and exported as a readable Markdown file on disk.

## Create the Entries Table with Migrations

All LazyTuiHub plugins share a single workspace SQLite database while keeping **independent table prefixes and migration tracks** so plugins never collide:

- Call `db.Table("entries")` and `db.Index("entries", "by_space_updated")` to get your plugin-prefixed SQL identifiers.
- Wrap your schema SQL in `MigrationStep.Sql(...)` and add it to `registration.Migrations` inside `Configure`. The host applies pending steps automatically on startup.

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

Notice `account_id` in the primary key: a workspace can host multiple isolated **data spaces** (defaulting to `"local"`). You never need to check users or roles—filtering by `db.CurrentSpace` keeps every space isolated automatically.

## Read and Write Inside Transactions

Wrap writes in `db.Transaction(EntriesCollection, AccessMode.Write, ..., itemId: draft.Date)` and single-item reads in `db.Open(EntriesCollection, AccessMode.Read, normalized)`. Passing the collection name and access mode lets the host check authorization for the active space before opening SQLite:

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

Register `DailyJournalStore` on `registration.Services` in `Configure` and point our HTTP endpoints at real persisted rows:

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

> If your plugin later runs in a multi-user workspace with item-level deny grants, filter list queries with `db.ReadScope(EntriesCollection)` as shown in [Core Contracts & Advanced Reference](./reference.md).

## Export Markdown Files and Register Lifecycle Hooks

Some files belong directly on disk. The host gives every plugin a private folder at `registration.PluginDataDirectory` (`<workspace>/plugins/<pluginId>`), where we write one `.md` file per day per space:

```csharp
private void ExportMarkdown(string space, JournalEntry entry)
{
    var spaceDir = Path.Combine(dataDirectory, space);
    Directory.CreateDirectory(spaceDir);
    var path = Path.Combine(spaceDir, $"{entry.Date}.md");
    File.WriteAllText(path, $"# {entry.Title}\n\n{entry.Summary}\n", new UTF8Encoding(false));
}
```

Pair that folder with `registration.Hooks` (and an optional `PurgeExports` capability marked with `DataLossNotice`):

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

Disabling a plugin **never** deletes stored data. `Cleanup` only runs when the user explicitly clears regenerable `.md` exports (leaving SQLite history intact), and `Uninstall` deletes the disk folder right before the host purges the plugin's SQLite tables automatically.

## Use Key-Value Stores for Settings and Expiring Logs

Not every piece of state deserves a SQL table. `registration.Storage` ships with two built-in JSON key-value stores that fit `DailyJournal`'s lightweight state:

- **`PluginKv` (node-local, shared across spaces)**: stores local OpenRouter settings (which we will wire up in Step 4).
- **`UserKv` (space-scoped, optional expiry)**: records a 7-day `llm_logs` entry after each run; adding the collection name to `registration.Retentions` lets the host sweep expired entries automatically in the background.

```csharp
// Declare collections eligible for background expiration in Configure
registration.Retentions.Add(DailyJournalStore.LogsCollection);

// Write a space-scoped generation log expiring in 7 days
storage.UserKv.Put(
    LogsCollection,
    $"{draft.Date}:{now.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)}",
    new JournalLlmLog(draft.Date, draft.Model, draft.UsedLlm, draft.Activities.Count, now),
    expiresAt: now.Add(TimeSpan.FromDays(7)),
    now: now
);
```

## Next Step

Entries now survive restarts and stay isolated per space, but we still need real daily activity to summarize. Continue to [Step 3: Collecting Activity Across Plugins](./peer-plugins.md) to pull today's events and articles from `Calendar` and `Articles`.
