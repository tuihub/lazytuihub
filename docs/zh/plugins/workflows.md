---
title: 第四步：调用 OpenRouter 生成摘要与定时运行
description: 为 DailyJournal 安全配置 OpenRouter API Key、编写三段式工作流与故障切换异常，并添加每日后台定时任务。
---

上一步我们已经能把当天的日程和文章整理成一份 `JournalDraft`。现在让 `DailyJournal` 调用 OpenRouter LLM 将这些原始清单润色为一段可读的每日总结（在没配 API Key 时自动回退到本地模板，保证开箱即用），并每天定时自动生成。

## 安全配置密钥与出站请求

先在 `DailyJournalOperations` 里增加一条配置命令，用 `SecretInput` 接收 OpenRouter API Key（它在 CLI 中自动隐藏回显，在 Web 开发者调试台中渲染为密码框），通过 `apiKey.Read()` 读取并存入第二步准备好的节点本地 `PluginKv`：

```csharp
[Capability("Configure the node-local OpenRouter API key and optional model")]
public object ConfigureOpenRouter(SecretInput apiKey, string? model = null)
{
    var settings = store.ConfigureOpenRouter(apiKey.Read(), model);
    return new
    {
        configured = !string.IsNullOrWhiteSpace(settings.ApiKey),
        model = settings.Model,
        baseUrl = settings.BaseUrl,
    };
}
```

因为所有插件共享同一个 DI 容器，为了防止不同插件的代理或重定向策略互相覆盖，出站 HTTP 请求需要用 `PluginProject.Id` 作为 Key 注册 `HttpMessageHandler`，再在 `OpenRouterSummarizer` 中按 Key 注入：

```csharp
// DailyJournalPlugin.Configure
var worker = registration.Configuration.GetValue<bool>("worker");
registration.Services.AddKeyedSingleton<HttpMessageHandler>(
    PluginProject.Id,
    (_, _) => new HttpClientHandler
    {
        AllowAutoRedirect = false,
        CheckCertificateRevocationList = worker,
        UseProxy = !worker,
    }
);
```

在 `OpenRouterSummarizer.SummarizeAsync` 里，如果当前节点没有配置 `ApiKey`（包括 `PluginKv` 和环境变量 `OPENROUTER_API_KEY`），直接走确定性本地模板并返回 `UsedLlm: false`；有密钥时再向 `{settings.BaseUrl}/chat/completions` 发起请求：

```csharp
public async Task<SummarizedJournalDraft> SummarizeAsync(JournalDraft draft, CancellationToken cancellationToken)
{
    var settings = store.ResolveOpenRouterSettings();
    var title = $"Daily Journal — {draft.Date}";
    if (string.IsNullOrWhiteSpace(settings.ApiKey))
    {
        return new(
            draft.Date,
            draft.Space,
            title,
            BuildDeterministicSummary(draft),
            "fallback/template",
            UsedLlm: false,
            draft.Activities
        );
    }

    var summary = await RequestCompletionAsync(draft, settings, cancellationToken);
    return new(draft.Date, draft.Space, title, summary, settings.Model, UsedLlm: true, draft.Activities);
}
```

## 用三段式工作流衔接本地数据与外部调用

为什么不直接在一个方法里依次调用 `CollectAsync`、`SummarizeAsync` 和 `Save`？

想想真实部署环境：很多用户会把主工作区放在内网 NAS 上，而把访问外部 LLM API 的出口网络放在另一台工作节点（Worker）上。把生成过程拆成三个节点后，宿主就能自动替你调度，不需要业务代码手写任何跨节点通信：

- **`daily-journal.collect`** 与 **`daily-journal.store`** 需要读写主工作区 SQLite，用 `RegisterOwned` 绑定到 `ExecutionTopology.PrimaryWorkspace`（永远落在权威主节点执行，不盲目重试）。
- **`daily-journal.summarize`** 是无状态的外部 HTTP 请求，用 `RegisterRepeatable` 注册；本地优先执行，一旦本地不可达或限流，宿主可自动切换到其他工作节点重试。

```csharp
private static void RegisterNodes(NodeRegistration nodes, IServiceProvider services)
{
    var collector = services.GetRequiredService<DailyJournalCollector>();
    var summarizer = services.GetRequiredService<OpenRouterSummarizer>();
    var store = services.GetRequiredService<DailyJournalStore>();

    nodes.RegisterOwned<string, JournalDraft>(
        new(
            "daily-journal.collect",
            "daily-journal",
            [PortDescriptor.Stream<string>(StreamNodes.Input)],
            [PortDescriptor.Stream<JournalDraft>(StreamNodes.Output)],
            ExecutionTopology.PrimaryWorkspace,
            new(PluginProject.Id, DailyJournalStore.EntriesCollection, AccessMode.Read)
        ),
        async (packet, _, token) =>
        {
            var draft = await collector.CollectAsync(packet.Value, token);
            return new DataPacket<JournalDraft>(
                draft,
                new DataReference("daily-journal.entry", draft.Date, draft.Space)
            );
        }
    );

    nodes.RegisterRepeatable<JournalDraft, SummarizedJournalDraft>(
        new(
            "daily-journal.summarize",
            "daily-journal",
            [PortDescriptor.Stream<JournalDraft>(StreamNodes.Input)],
            [PortDescriptor.Stream<SummarizedJournalDraft>(StreamNodes.Output)]
        ),
        (draft, _, token) => summarizer.SummarizeAsync(draft, token)
    );

    nodes.RegisterOwned<SummarizedJournalDraft, JournalEntry>(
        new(
            "daily-journal.store",
            "daily-journal",
            [PortDescriptor.Stream<SummarizedJournalDraft>(StreamNodes.Input)],
            [PortDescriptor.Stream<JournalEntry>(StreamNodes.Output)],
            ExecutionTopology.PrimaryWorkspace,
            new(PluginProject.Id, DailyJournalStore.EntriesCollection, AccessMode.Write)
        ),
        (packet, _, _) =>
        {
            var entry = store.Save(packet.Value);
            collector.TrySyncCalendarMilestone(entry);
            var reference = new DataReference("daily-journal.entry", entry.Date, packet.Value.Space);
            return Task.FromResult(new DataPacket<JournalEntry>(entry, reference));
        }
    );
}
```

编写可重复节点时牢记两条安全习惯：

1. **绝不把密钥塞进跨节点数据包**：`JournalDraft` 只携带日期、空间和活动列表，不包含 `ApiKey`；每个执行节点都从自己的本地 `PluginKv` 或配置中读取密钥。
2. **用异常类型区分临时故障与确定性拒绝**：网络超时、`429` 或 `5xx` 抛出 `InstanceUnavailableException`（允许切到其他节点重试）；`400`、`401` 或畸形响应 JSON 抛出 `PacketRejectedException`（立即停止，不在节点间重复放大错误）。

```csharp
private static void EnsureSuccessResponse(HttpStatusCode statusCode, string body)
{
    if (statusCode is >= HttpStatusCode.OK and < HttpStatusCode.Ambiguous)
        return;
    var code = (int)statusCode;
    if (statusCode == HttpStatusCode.TooManyRequests || code >= 500)
        throw new InstanceUnavailableException($"OpenRouter returned transient HTTP {code}.");
    throw new PacketRejectedException(
        $"OpenRouter rejected the completion request with HTTP {code}.",
        new HttpRequestException(string.IsNullOrWhiteSpace(body) ? $"HTTP {code}" : body)
    );
}
```

## 串联工作流并暴露生成接口

在 `Configure` 中用 `StreamWorkflow.Chain` 把三个节点首尾相连，并在 `DailyJournalGenerator` 中通过 `workflows.CollectAsync<JournalEntry>` 触发执行。最后把 `POST /entries/{date}:generate` 路由与 `[Capability]` `Generate` 方法都接到同一个 `DailyJournalGenerator` 上：

```csharp
// DailyJournalPlugin.Configure
registration.DataTypes.Add("daily-journal.entry");
registration.RegisterNodes = RegisterNodes;
registration.Workflows.Add(
    StreamWorkflow.Chain(
        GenerateWorkflow,
        [
            PipelineNode.Create("collect", "daily-journal.collect"),
            PipelineNode.Create("summarize", "daily-journal.summarize"),
            PipelineNode.Create("store", "daily-journal.store"),
        ],
        boundaryInput: true,
        boundaryOutput: true
    )
);
```

```csharp
internal sealed class DailyJournalGenerator(IWorkflowExecutor workflows, IWebEventBroadcaster? broadcaster)
{
    public async Task<JournalEntry> GenerateAsync(string? date, CancellationToken cancellationToken)
    {
        var dateKey = DailyJournalDates.ParseOrToday(date);
        var entries = await workflows.CollectAsync<JournalEntry>(
            DailyJournalPlugin.GenerateWorkflow,
            dateKey,
            cancellationToken
        );
        var entry = entries[^1];
        broadcaster?.Publish(PluginProject.Id, "journal.updated", new { date = entry.Date, usedLlm = entry.UsedLlm });
        return entry;
    }
}
```

现在通过 CLI 执行 `configure-open-router` 和 `generate`，或调用 `POST /api/plugins/lazytuihub.plugin.examples.daily-journal/entries/2026-12-19:generate`，整条「采集 -> 摘要 -> 落盘 + 日历里程碑」流水线已经全部打通。

## 添加每日后台定时任务

为了让插件每天自动生成当天的总结，在 `Configure` 中注册一个 `PluginTask`。把任务依赖的工作流名 `[GenerateWorkflow]` 传给宿主，宿主就会在启动前核验工作流是否健康，并在退出或停用插件时通过 `stoppingToken` 协作取消：

```csharp
registration.Tasks.Add(new("daily-journal.auto", [GenerateWorkflow], RunScheduledLoopAsync));

private static async Task RunScheduledLoopAsync(IServiceProvider services, CancellationToken stoppingToken)
{
    var options = services.GetRequiredService<DailyJournalOptions>();
    var generator = services.GetRequiredService<DailyJournalGenerator>();
    using var timer = new PeriodicTimer(options.ScheduleInterval);
    while (await timer.WaitForNextTickAsync(stoppingToken))
    {
        try
        {
            await generator.GenerateAsync(DailyJournalDates.TodayUtc(), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            LogScheduledGenerationFailed(logger, error);
        }
    }
}
```

## 下一步

至此，`DailyJournal` 的后端功能已经全部完成。最后一步进入 [第五步：添加 Web 页面与全局搜索](./web-ui.md)，把它变成侧栏里一个能点击跳转、能全局搜到的完整界面。
