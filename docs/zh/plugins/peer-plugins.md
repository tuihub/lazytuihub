---
title: 第三步：汇总其他插件的今日动态
description: 以可选协作方式从官方 Calendar 和 Articles 插件读取当天动态，并向日历回写每日总结里程碑。
---

一篇每日总结的价值在于不必手动抄录今天做过什么。这一步我们来编写 `DailyJournalCollector`，自动从官方的 **日历（`Calendar`）** 和 **阅读器（`Articles`）** 插件采集当天动态，并在生成总结后向日历回写一条里程碑记录——而且即使用户停用了其中一个插件，`DailyJournal` 依然能正常工作。

## 声明可选协作关系

回到第一步的 `LazyTuiHub.Plugin.Examples.DailyJournal.csproj`，为 `Calendar` 和 `Articles` 加上带 `PluginRelation="CompatibleWith"` 的项目引用：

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

这里有三个小细节：

- **`CompatibleWith` 与 `Requires` 的区别**：如果用 `Requires`，对方未启用时宿主会阻止当前插件激活；这里选用 `CompatibleWith`，表示“对方在就协作，对方不在也照常启动”。
- **`PluginAlias`**：编译期会自动生成常量 `PluginProject.Calendar` 和 `PluginProject.Articles`，避免手写长插件 ID。
- **部署时无需复制对方 DLL**：放到 `plugins/lazytuihub.plugin.examples.daily-journal/` 时只放 `DailyJournal` 自己的程序集，宿主会自动把已激活的对等插件解析到加载上下文中。

## 安全读取日程与文章

在 `DailyJournalPlugin.Configure` 里用 `registration.HasPeer(...)` 询问宿主对端是否处于激活状态，再传入 `DailyJournalCollector`：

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

因为 `Calendar` 与 `Articles` 是可选依赖，当它们被停用时对应的程序集并未加载。所以把实际引用 `ICalendarApi` / `IArticleApi` 的代码放进标注了 `[MethodImpl(MethodImplOptions.NoInlining)]` 的私有方法里，确保只有在 `hasCalendarPeer` 为 `true` 时 .NET 才会触发对端类型加载：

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

采集文章采用完全相同的套路：解析 `services.GetService<IArticleApi>()`，调用 `ListArticlesAsync(new ListArticlesRequest { PageSize = 30 }, cancellationToken)` 筛出当天发布或已读的文章，并记录为 `source = "articles"`。若当前调用方没有读取对方插件的权限，捕获 `AccessDeniedException` 后跳过该来源即可，不影响其他来源的汇总。

## 生成跨插件资源链接

注意到上面每一条 `JournalActivityItem` 都顺手记下了一个 `resourceUri`，例如：

```text
lazytuihub://local/tuihub.calendar/calendars/<calId>/events/<eventId>?date=2026-12-19
lazytuihub://local/tuihub.articles/articles/<articleId>
```

这种 `lazytuihub://<空间>/<插件短键>/<资源路径>` 格式在 LazyTuiHub 里既是权限目标，也是跨插件深链。你完全不需要知道日历或阅读器的前端 URL 长什么样——到了第五步，前端只需把这条 URI 交给 `context.openResource(uri)`，宿主就会直接把用户带到对应插件的详情页。

## 向日历回写每日总结里程碑

跨插件协作也是双向的。保存完一篇每日总结后，`DailyJournalCollector` 还会通过 `ICalendarLedger` 在日历中创建一个名为「每日总结」的只读插件日历，幂等写入一条当天的全天里程碑，并附带指向当前日记的 `entry.ResourceUri`：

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

这就是为什么前面在采集日历事件时跳过了 `daily-journal-` 前缀的 `IcalUid`——这样同一天反复重新生成日记时，不会把自己刚写入的里程碑又当成新动态重新采集一遍。

## 下一步

现在我们已经能自动汇总当天的真实动态，并整理成一份 `JournalDraft`。接下来进入 [第四步：调用 OpenRouter 生成摘要与定时运行](./workflows.md)，接入 LLM 摘要并让它每天自动运行。
