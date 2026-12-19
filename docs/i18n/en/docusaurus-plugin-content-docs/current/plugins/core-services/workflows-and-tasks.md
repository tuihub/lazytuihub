---
title: Workflows & Background Tasks
description: Split Owned and Repeatable nodes for transparent multi-node failover, classify upstream exceptions properly, and write cooperatively cancelled PluginTask loops.
sidebar_position: 3
---

When the primary workspace runs on a private NAS while outbound API access lives on a separate worker (`--worker=true`), splitting logic into **Owned** nodes (pinned to primary for SQLite I/O, never blindly retried) and **Repeatable** nodes (stateless, local-first, automatically failing over to healthy workers) lets the host schedule across nodes transparently:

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

## Registering Nodes, Chaining & Executing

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

Inject `IWorkflowExecutor` in endpoints, CLI capabilities, or tasks and call `await workflows.CollectAsync<Bookmark>("acme.bookmarks.refresh", bookmarkId, token)`.

## Secret Isolation & Failover Exceptions

Two rules govern every repeatable node:

1. **Never put secrets in packets**: Payloads crossing node boundaries must carry business data only—never API keys or cookies. Each executing node reads credentials from its own local `PluginKv` or environment config.
2. **Classify transient vs. deterministic failures**: Throw `InstanceUnavailableException` on timeouts, `429`, or `5xx` (enables worker failover); throw `PacketRejectedException` on `400`/`401`/`403`/`404` or malformed responses (halts immediately without amplifying invalid calls):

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

When handling `PipelineExecutionException` in HTTP routes, rethrow `AccessDeniedException` / `AccessRequiredException` for host auth middleware, map `PacketRejectedException` to `400`, and map `InstanceUnavailableException` to `503`.

## Background Tasks (`PluginTask`)

Register periodic loops on `registration.Tasks` with the workflow names they depend on so the host validates feasibility at boot and cancels cooperatively via `stoppingToken`. Rethrow `OperationCanceledException` when `stoppingToken.IsCancellationRequested`, while catching transient per-tick failures so one outage does not terminate the loop:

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
