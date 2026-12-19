---
title: "Step 3: Collecting Activity Across Plugins"
description: Optionally read today's schedule and articles from Calendar and Articles, link them with resource URIs, and write a milestone back to Calendar.
---

A daily journal shines when you do not have to copy-paste what you did. In this step we build `DailyJournalCollector` to pull today's events from **Calendar** and today's reading from **Articles**, and write a milestone back to Calendar—while keeping both peer plugins completely optional.

## Declare Optional Peer Dependencies

Open `LazyTuiHub.Plugin.Examples.DailyJournal.csproj` from Step 1 and add `CompatibleWith` references to `Calendar` and `Articles`:

```xml
<ItemGroup>
  <ProjectReference Include="../../src/LazyTuiHub.Sdk/LazyTuiHub.Sdk.csproj" />
  <ProjectReference Include="../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/LazyTuiHub.Plugin.TuiHub.Calendar.csproj"
                    PluginRelation="CompatibleWith"
                    PluginVersionRange="[1.0.0,2.0.0)"
                    PluginAlias="Calendar" />
  <ProjectReference Include="../../plugins/LazyTuiHub.Plugin.TuiHub.Articles/LazyTuiHub.Plugin.TuiHub.Articles.csproj"
                    PluginRelation="CompatibleWith"
                    PluginVersionRange="[1.0.0,2.0.0)"
                    PluginAlias="Articles" />
</ItemGroup>
```

Three small details to keep in mind:

- **`CompatibleWith` vs. `Requires`**: `Requires` blocks your plugin if the target is missing or disabled; `CompatibleWith` means "integrate if active, keep running standalone if not."
- **`PluginAlias`**: Generates `PluginProject.Calendar` and `PluginProject.Articles` constants at build time so you never hardcode long plugin IDs.
- **Do not copy peer DLLs**: When staging `plugins/lazytuihub.plugin.examples.daily-journal/`, copy only `DailyJournal`'s own DLL—the host resolves active peers into the load context automatically so interfaces match.

## Safely Query Calendar Events and Articles

In `DailyJournalPlugin.Configure`, ask the host which optional peers are active via `registration.HasPeer(...)` and pass those flags into `DailyJournalCollector`:

```csharp
var hasCalendarPeer = registration.HasPeer(PluginProject.Calendar);
var hasArticlesPeer = registration.HasPeer(PluginProject.Articles);

registration.Services.AddSingleton(services => new DailyJournalCollector(
    services,
    registration.Storage.Db,
    hasCalendarPeer,
    hasArticlesPeer
));
```

Because `Calendar` and `Articles` are optional, their assemblies are not loaded when disabled. Isolate any code mentioning `ICalendarApi` or `IArticleApi` inside private methods marked `[MethodImpl(MethodImplOptions.NoInlining)]` so .NET only resolves those types when `HasPeer` is `true`:

```csharp
using System.Runtime.CompilerServices;
using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Calendar.Api;
using Microsoft.Extensions.DependencyInjection;

[MethodImpl(MethodImplOptions.NoInlining)]
private async Task CollectCalendarActivitiesAsync(
    List<JournalActivityItem> target,
    string space,
    string dateKey,
    DateTimeOffset dayStartUtc,
    DateTimeOffset dayEndUtc,
    CancellationToken cancellationToken
)
{
    var calendarApi = services.GetService<ICalendarApi>();
    if (calendarApi is null)
        return;

    var response = await calendarApi.QueryOccurrencesAsync(
        new QueryOccurrencesRequest
        {
            RangeStartTime = Timestamp.FromDateTimeOffset(dayStartUtc),
            RangeEndTime = Timestamp.FromDateTimeOffset(dayEndUtc),
            ViewerTimeZone = "UTC",
        },
        cancellationToken
    );

    foreach (var occurrence in response.Occurrences)
    {
        if (occurrence.IcalUid.StartsWith("daily-journal-", StringComparison.Ordinal))
            continue;

        var baseUri = ResourceUri.InSpace(PluginProject.Calendar, space, occurrence.CalendarEvent.Split('/'));
        var resourceUri = $"{baseUri}?date={Uri.EscapeDataString(dateKey)}";
        target.Add(
            new("calendar", occurrence.Summary, occurrence.Description, resourceUri, occurrence.StartTime?.ToDateTimeOffset())
        );
    }
}
```

Articles follow the exact same pattern: resolve `services.GetService<IArticleApi>()`, call `ListArticlesAsync(new ListArticlesRequest { PageSize = 30 }, cancellationToken)`, keep items published that day (or read undated items), and record them with `source = "articles"`. If the caller lacks read access to a peer, catch `AccessDeniedException` and skip that source cleanly.

## Attach Cross-Plugin Resource URIs

Notice the `resourceUri` we stored on each `JournalActivityItem`:

```text
lazytuihub://local/tuihub.calendar/calendars/<calId>/events/<eventId>?date=2026-12-19
lazytuihub://local/tuihub.articles/articles/<articleId>
```

This `lazytuihub://<space>/<pluginKey>/<path>` URI serves both as a permission target and as an in-app deep-link. You never have to hardcode Calendar's or Reader's frontend routes—in Step 5, our Web UI will hand this URI directly to `context.openResource(uri)` to jump straight to that event or article.

## Write Milestones Back to Calendar

Cross-plugin collaboration goes both ways. After saving a journal entry, `DailyJournalCollector` resolves `ICalendarLedger` to idempotently upsert an all-day milestone into a read-only plugin calendar, linking back to `entry.ResourceUri`:

```csharp
[MethodImpl(MethodImplOptions.NoInlining)]
private void SyncCalendarMilestoneCore(JournalEntry entry)
{
    var ledger = services.GetService<ICalendarLedger>();
    if (ledger is null)
        return;

    var date = DailyJournalDates.ParseExact(entry.Date);
    var spec = new PluginCalendarSpec(
        PluginProject.Id,
        "daily-journal",
        "Daily Journal",
        LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "每日总结" },
        Description: "Generated daily journal summaries",
        Color: "#0f766e"
    );
    var milestone = new PluginCalendarEventDraft(
        Uid: $"daily-journal-{entry.Date}",
        Summary: $"Daily Journal ({entry.Date})",
        AllDay: true,
        StartDate: date,
        EndDate: date.AddDays(1),
        Description: entry.Summary,
        Uri: entry.ResourceUri,
        Categories: ["journal"]
    );
    ledger.UpsertPluginEvents(new(spec, [milestone]));
}
```

That is also why `CollectCalendarActivitiesAsync` skips occurrences whose `IcalUid` starts with `daily-journal-`—regenerating the same day will never feed its own milestone back into the draft.

## Next Step

We now collect real daily activity into a structured `JournalDraft`. Continue to [Step 4: OpenRouter Summarization & Daily Schedule](./workflows.md) to summarize drafts with an LLM and run generation automatically every day.
