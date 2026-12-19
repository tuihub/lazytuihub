---
title: 工作流与后台任务
description: 通过区分 Owned 与 Repeatable 节点实现多节点透明故障切换，正确分类故障异常，并编写协作取消的后台定时任务。
sidebar_position: 3
---

当主工作区部署在内网 NAS、而外部 API 出口位于另一台工作节点（`--worker=true`）时，将业务拆分为 **所有权节点**（Owned，落在主节点读写 SQLite，不盲目重试）与 **可重复节点**（Repeatable，无状态、本地优先且失败时自动切到健康工作节点），宿主即可透明完成跨节点调度：

```mermaid
sequenceDiagram
    participant Caller as HTTP / CLI / Task
    participant Primary as Primary Host (SQLite)
    participant Worker as Worker Node (--worker=true)
    participant Remote as External API

    Caller->>Primary: IWorkflowExecutor.CollectAsync("acme.bookmarks.refresh")
    Primary->>Primary: Owned Node (read SQLite)
    Primary->>Remote: Repeatable Node (local attempt)
    Remote--xPrimary: 429 / Timeout -> InstanceUnavailableException
    Primary->>Worker: Failover repeatable packet
    Worker->>Remote: Retry call
    Remote-->>Worker: 200 OK
    Worker-->>Primary: Return typed packet
    Primary->>Primary: Owned Node (write SQLite)
    Primary-->>Caller: Result
```

## 注册节点、串联流水线与触发执行

```csharp
registration.DataTypes.Add("acme.bookmarks.snapshot");
registration.RegisterNodes = (nodes, services) =>
{
    var store = services.GetRequiredService<BookmarksStore>();
    var fetcher = services.GetRequiredService<PageMetadataFetcher>();

    nodes.RegisterOwned<string, BookmarkTarget>(
        new(
            "acme.bookmarks.load",
            "bookmarks",
            [PortDescriptor.Stream<string>(StreamNodes.Input)],
            [PortDescriptor.Stream<BookmarkTarget>(StreamNodes.Output)],
            ExecutionTopology.PrimaryWorkspace,
            new(PluginProject.Id, "items", AccessMode.Read)
        ),
        (packet, _, _) =>
        {
            var target = store.LoadTarget(packet.Value);
            return Task.FromResult(
                new DataPacket<BookmarkTarget>(target, new DataReference("acme.bookmarks.snapshot", target.Id, target.Space))
            );
        }
    );

    nodes.RegisterRepeatable<BookmarkTarget, BookmarkSnapshot>(
        new(
            "acme.bookmarks.fetch",
            "bookmarks",
            [PortDescriptor.Stream<BookmarkTarget>(StreamNodes.Input)],
            [PortDescriptor.Stream<BookmarkSnapshot>(StreamNodes.Output)]
        ),
        (target, _, token) => fetcher.FetchAsync(target, token)
    );

    nodes.RegisterOwned<BookmarkSnapshot, Bookmark>(
        new(
            "acme.bookmarks.save",
            "bookmarks",
            [PortDescriptor.Stream<BookmarkSnapshot>(StreamNodes.Input)],
            [PortDescriptor.Stream<Bookmark>(StreamNodes.Output)],
            ExecutionTopology.PrimaryWorkspace,
            new(PluginProject.Id, "items", AccessMode.Write)
        ),
        (packet, _, _) =>
        {
            var saved = store.SaveSnapshot(packet.Value);
            return Task.FromResult(
                new DataPacket<Bookmark>(saved, new DataReference("acme.bookmarks.snapshot", saved.Id, packet.Value.Space))
            );
        }
    );
};

registration.Workflows.Add(
    StreamWorkflow.Chain(
        "acme.bookmarks.refresh",
        [
            PipelineNode.Create("load", "acme.bookmarks.load"),
            PipelineNode.Create("fetch", "acme.bookmarks.fetch"),
            PipelineNode.Create("save", "acme.bookmarks.save"),
        ],
        boundaryInput: true,
        boundaryOutput: true
    )
);
```

在 HTTP 端点、CLI 或后台任务中注入 `IWorkflowExecutor`，调用 `await workflows.CollectAsync<Bookmark>("acme.bookmarks.refresh", bookmarkId, token)` 收集输出。

## 密钥隔离与故障切换异常

编写可重复节点必须遵守两条硬规则：

1. **数据包绝不携带密钥**：跨节点流转的载荷仅含业务数据，不包含 API Key 或 Cookie；每个执行节点都应从本地 `PluginKv` 或自身环境配置读取凭证。
2. **明确区分可重试故障与确定性拒绝**：网络超时、`429` 或 `5xx` 抛 `InstanceUnavailableException`（允许切到其他节点重试）；`400`/`401`/`403`/`404` 或畸形响应抛 `PacketRejectedException`（立即停止，防止放大错误）：

```csharp
static void EnsureUpstreamSuccess(HttpStatusCode statusCode, string body)
{
    if (statusCode is >= HttpStatusCode.OK and < HttpStatusCode.Ambiguous)
        return;
    if (statusCode == HttpStatusCode.TooManyRequests || (int)statusCode >= 500)
        throw new InstanceUnavailableException($"Upstream transient HTTP {(int)statusCode}.");
    throw new PacketRejectedException(
        $"Upstream rejected request with HTTP {(int)statusCode}.",
        new HttpRequestException(string.IsNullOrWhiteSpace(body) ? $"HTTP {(int)statusCode}" : body)
    );
}
```

在 HTTP 端点捕获 `PipelineExecutionException` 时，遇到 `AccessDeniedException` / `AccessRequiredException` 应原样重抛交由宿主处理，`PacketRejectedException` 映射 `400`，`InstanceUnavailableException` 映射 `503`。

## 后台定时任务（`PluginTask`）

向 `registration.Tasks` 注册后台循环时传入依赖的工作流名列表，宿主会在启动期核验可行性，并在停机或停用时通过 `stoppingToken` 协作取消。务必在 `stoppingToken.IsCancellationRequested` 时向上抛出取消异常，同时捕获单次瞬时失败以免杀死整个循环：

```csharp
registration.Tasks.Add(new("acme.bookmarks.auto-refresh", ["acme.bookmarks.refresh"], RunLoopAsync));

private static async Task RunLoopAsync(IServiceProvider services, CancellationToken stoppingToken)
{
    var workflows = services.GetRequiredService<IWorkflowExecutor>();
    using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
    while (await timer.WaitForNextTickAsync(stoppingToken))
    {
        try
        {
            await workflows.RunAsync("acme.bookmarks.refresh", cancellationToken: stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            LogRefreshFailed(logger, error);
        }
    }
}
```
