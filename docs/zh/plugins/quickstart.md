---
title: 第一步：跑通第一个插件
description: 用二十多行 C# 创建 DailyJournal 骨架，暴露第一条 CLI 命令与 HTTP 接口并在本地加载运行。
---

在这一步，我们先不碰数据库、网络请求或前端界面，只用最少的代码把 **「每日总结（DailyJournal）」** 插件骨架建起来，确认它能被宿主正常加载，并能通过 CLI 和 HTTP 给出响应。

## 创建插件项目

每个插件都是一个独立的 .NET 10 类库项目。先创建一个 `LazyTuiHub.Plugin.Examples.DailyJournal.csproj`：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <PluginId>lazytuihub.plugin.examples.daily-journal</PluginId>
    <Title>Daily Journal</Title>
    <PluginVersion>1.0.0</PluginVersion>
    <ImplicitUsings>enable</ImplicitUsings>
    <EnableDynamicLoading>true</EnableDynamicLoading>
  </PropertyGroup>
  <ItemGroup>
    <PluginEntryPoint Include="Server" Type="$(RootNamespace).DailyJournalPlugin" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/LazyTuiHub.Sdk/LazyTuiHub.Sdk.csproj" />
  </ItemGroup>
</Project>
```

只需要记住这里的三项声明：

- **`PluginId`**：采用全小写点分命名 `lazytuihub.plugin.<发布者>.<名称>`（例如 `lazytuihub.plugin.examples.daily-journal`）。
- **`PluginEntryPoint`**：告诉宿主插件的服务端入口类是 `DailyJournalPlugin`（类本身可以是 `internal`，提供无参构造函数即可）。
- **`LazyTuiHub.Sdk`**：编译时会自动根据项目属性把清单嵌入 DLL，同时生成 `PluginProject.Id` 常量供代码直接引用。

## 编写入口、第一条命令与 HTTP 路由

接着写一个极简入口 `DailyJournalPlugin.cs` 和一条测试动作 `DailyJournalOperations.cs`。现在它还不会存数据，只是返回一条当天的预览对象，让我们先把整条链路跑通：

```csharp
using System.Globalization;
using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed class DailyJournalPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        registration.AddCapabilities<DailyJournalOperations>("daily-journal");

        registration.MapEndpoints = endpoints =>
        {
            endpoints.MapGet(
                "/entries",
                () => Results.Ok(new { entries = Array.Empty<object>(), status = "ready" })
            );
        };
    }
}

internal sealed class DailyJournalOperations
{
    [Capability("Generate or refresh a daily journal entry (YYYY-MM-DD, defaults to today UTC)")]
    public object Generate(string? date = null)
    {
        var day = string.IsNullOrWhiteSpace(date)
            ? DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : date.Trim();
        return new
        {
            date = day,
            title = $"Daily Journal — {day}",
            summary = $"Preview journal entry for {day}.",
        };
    }
}
```

短短两行注册就已经替我们完成了两件关键接入：

- **`AddCapabilities<DailyJournalOperations>("daily-journal")`**：带有 `[Capability]` 标注的公开方法会自动同时注册到 CLI（`--command daily-journal --action generate`）和 Web 开发者调试台。
- **`MapEndpoints`**：你注册的 `/entries` 会被宿主自动挂载到 `/api/plugins/lazytuihub.plugin.examples.daily-journal/entries`。宿主会自动处理未激活返回 `404`、登录鉴权与请求头绑定，无需手写中间件。

## 放入本地工作区验证

编译插件后，在宿主的插件目录（默认是可执行文件旁的 `plugins/`，也可以通过 `--plugin-directory` 指定）中为插件建立与 `PluginId` 同名的子目录，放入编译好的 DLL：

```text
plugins/
├── plugins.json
└── lazytuihub.plugin.examples.daily-journal/
    └── LazyTuiHub.Plugin.Examples.DailyJournal.dll
```

在 `plugins/plugins.json` 的数组里追加一条记录：

```json
{
  "id": "lazytuihub.plugin.examples.daily-journal",
  "assembly": "LazyTuiHub.Plugin.Examples.DailyJournal.dll",
  "required": false
}
```

现在通过 CLI 检查加载状态，并调用刚才写好的命令与 HTTP 接口：

```sh
# 1. 确认插件已发现并激活（activation 为 active）
mise run run:cli -- --plugin-directory /path/to/plugins --command plugins --action list

# 2. 调用刚注册的 [Capability] 命令，立刻看到预览输出
mise run run:cli -- --plugin-directory /path/to/plugins --command daily-journal --action generate

# 3. 启动宿主后访问插件 HTTP 路由
curl http://127.0.0.1:5170/api/plugins/lazytuihub.plugin.examples.daily-journal/entries
```

如果 `plugins.json` 拼写错误或插件启动抛出异常，宿主不会崩溃，而是将该插件标记为 `blocked` 或 `failed`，并在 `plugins list` 与 Web「设置 -> 插件」中显示具体原因。

## 下一步

现在插件已经跑通了，但生成的预览一关闭就消失了。接下来进入 [第二步：保存日记数据](./storage-and-spaces.md)，把日记持久化到工作区 SQLite 并导出为 Markdown 文件。
