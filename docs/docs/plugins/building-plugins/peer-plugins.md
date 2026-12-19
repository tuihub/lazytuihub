---
title: 对等插件协作
description: 声明插件依赖关系，使用 HasPeer 与 NoInlining 安全隔离可选对等插件，并向官方日历回写只读里程碑。
sidebar_position: 3
---

同进程架构允许插件在工作流节点之外直接消费对等插件的公开 C# 服务。核心设计决策是区分**强依赖**与**可选增强**，并在可选依赖停用时防止 .NET JIT 提前加载缺失程序集。

## 声明依赖与别名

在 `.csproj` 中为对等插件引用附加 `PluginRelation`（`Requires` 或 `CompatibleWith`，语义矩阵见 [生命周期与隔离边界](../architecture/lifecycle-and-isolation.md)）、`PluginVersionRange` 与 `PluginAlias`：

```xml
<ItemGroup>
  <PackageReference Include="LazyTuiHub.Plugin.TuiHub.Calendar"
                    Version="1.0.0"
                    PluginRelation="CompatibleWith"
                    PluginVersionRange="[1.0.0,2.0.0)"
                    PluginAlias="Calendar" />
</ItemGroup>
```

`PluginAlias` 会在编译期生成常量 `PluginProject.Calendar`。打包部署时**切勿**复制对等插件的 DLL，宿主会自动从其自身目录加载。

## 用 `HasPeer` + `NoInlining` 隔离可选依赖

对 `CompatibleWith` 依赖而言，对方停用时对应程序集不会加载。如果方法体直接出现对端类型，即便外层包了 `if`，JIT 编译该方法时仍可能抛出 `FileNotFoundException`。

必须把触碰对端类型的逻辑独立进标注 `[MethodImpl(MethodImplOptions.NoInlining)]` 的辅助方法，并在调用前用启动期 `registration.HasPeer(...)`（或运行期 `IPluginAvailability.IsActive(...)`）守卫：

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

多用户环境下调用方可能对本插件有权限但对某个对等插件无权，因此可选跨插件调用应捕获 `AccessDeniedException` 优雅跳过。记录资源引用时构造规范 `lazytuihub://` URI，前端即可直接通过 `context.openResource(uri)` 跳转。

## 向官方日历回写只读里程碑

官方 `Calendar` 插件暴露 `ICalendarLedger`，允许其他插件在自身命名空间下幂等维护只读日历事件并附带返回本插件的深链：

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

如果插件同时既读日历又回写日历，请在写入时使用固定 `Uid` 前缀并在读取时过滤该前缀，避免反复触发形成自循环。
