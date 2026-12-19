---
title: Peer Plugin Collaboration
description: Declare plugin dependencies, isolate optional peers with HasPeer and NoInlining, and publish read-only milestones to the official Calendar plugin.
sidebar_position: 3
---

In-process hosting lets plugins consume public C# services exposed by sibling plugins directly. The core design choice is distinguishing **hard dependencies** from **optional enhancements**—and preventing eager JIT type loading when an optional peer is disabled.

## Declaring Dependencies & Aliases

Attach `PluginRelation` (`Requires` or `CompatibleWith`; see [Lifecycle & Isolation Boundaries](../architecture/lifecycle-and-isolation.md)), `PluginVersionRange`, and `PluginAlias` to peer references in `.csproj`:

```xml
<ItemGroup>
  <PackageReference Include="LazyTuiHub.Plugin.TuiHub.Calendar"
                    Version="1.0.0"
                    PluginRelation="CompatibleWith"
                    PluginVersionRange="[1.0.0,2.0.0)"
                    PluginAlias="Calendar" />
</ItemGroup>
```

`PluginAlias` generates `PluginProject.Calendar` at compile time. Never copy peer DLLs into your own deployment folder—the host loads active peers from their own directories.

## Isolating Optional Peers with `HasPeer` & `NoInlining`

When a `CompatibleWith` peer is disabled, its DLL is not loaded. If a method references peer types directly—even inside an `if` branch—the JIT may throw `FileNotFoundException` while compiling that method.

Move all code touching peer types into a separate `[MethodImpl(MethodImplOptions.NoInlining)]` helper guarded by startup `registration.HasPeer(...)` (or runtime `IPluginAvailability.IsActive(...)`):

```csharp
using System.Runtime.CompilerServices;
using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Calendar.Api;
using Microsoft.Extensions.DependencyInjection;

internal sealed class PeerCollector(IServiceProvider services, bool hasCalendarPeer)
{
    public async Task<IReadOnlyList<PeerItem>> CollectAsync(
        string space,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken token
    )
    {
        var items = new List<PeerItem>();
        if (hasCalendarPeer)
            await CollectCalendarCoreAsync(items, space, startUtc, endUtc, token);
        return items;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private async Task CollectCalendarCoreAsync(
        List<PeerItem> target,
        string space,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken token
    )
    {
        var calendarApi = services.GetService<ICalendarApi>();
        if (calendarApi is null)
            return;

        QueryOccurrencesResponse response;
        try
        {
            response = await calendarApi.QueryOccurrencesAsync(
                new QueryOccurrencesRequest
                {
                    RangeStartTime = Timestamp.FromDateTimeOffset(startUtc),
                    RangeEndTime = Timestamp.FromDateTimeOffset(endUtc),
                    ViewerTimeZone = "UTC",
                },
                token
            );
        }
        catch (AccessDeniedException)
        {
            return;
        }

        foreach (var occurrence in response.Occurrences)
        {
            var uri = ResourceUri.InSpace(PluginProject.Calendar, space, occurrence.CalendarEvent.Split('/'));
            target.Add(new("calendar", occurrence.Summary, uri));
        }
    }
}
```

Under fine-grained multi-user grants, a caller may have access to your plugin without access to a peer, so catch `AccessDeniedException` on optional reads. Storing canonical `lazytuihub://` URIs lets your frontend jump into peer views via `context.openResource(uri)`.

## Publishing Milestones to Calendar

The official `Calendar` plugin exposes `ICalendarLedger` so peer plugins can idempotently maintain read-only calendars with deep links back to their own pages:

```csharp
[MethodImpl(MethodImplOptions.NoInlining)]
private static void WriteMilestone(IServiceProvider services, DateOnly date, string summary, string entryUri)
{
    var ledger = services.GetService<ICalendarLedger>();
    if (ledger is null)
        return;

    var spec = new PluginCalendarSpec(
        PluginProject.Id,
        "my-milestones",
        "My Milestones",
        LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "我的里程碑" },
        Color: "#0f766e"
    );
    var milestone = new PluginCalendarEventDraft(
        Uid: $"my-milestone-{date:yyyy-MM-dd}",
        Summary: $"Milestone ({date:yyyy-MM-dd})",
        AllDay: true,
        StartDate: date,
        EndDate: date.AddDays(1),
        Description: summary,
        Uri: entryUri
    );
    ledger.UpsertPluginEvents(new(spec, [milestone]));
}
```

If your plugin both reads from and writes to `Calendar`, give written events a stable `Uid` prefix and exclude that prefix during reads to prevent self-feeding loops.
