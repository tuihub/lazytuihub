---
status: proposed
category: architecture
---
# MVP node ports, synchronized delivery, and state

English | [中文](2026-11-17-mvp-node-execution.zh.md)

## Effective contract and boundaries

This Note defines the port, synchronization, backpressure, and local-state contracts executed by the [framework runner](2026-11-17-mvp-framework.en.md) and exercised in [WorkflowDemo](../../tests/RssDemo/WorkflowDemo.cs).

### Port declarations and delivery modes

Modules declare node names, zero or more named inputs/outputs, concrete data types, delivery modes, and one async execution function. Source, transform, and sink roles emerge from port combinations rather than distinct execution engines. Edges require exact matches on both data type and delivery mode; plugins own conversion, deduplication, and retry semantics.

| Contract | Streaming port | Synchronized port |
| --- | --- | --- |
| Delivery | Delivers available payloads promptly under backpressure (FIFO per local queue). | Aligns all declared synchronized inputs by exact `messageKey` string and delivers the complete group in one read. |
| Ordering | No business ordering guaranteed across different streams. | Honors declared dependencies per associated key; different keys advance independently. |
| Reading | Node consumes messages individually as they arrive. | Node receives the complete synchronized group atomically. |
| Primary cost | Transport, bounded ingress queues, and buffering. | Alignment wait plus in-memory retention of incomplete key groups. |

### Synchronized delivery and lifecycle semantics

```text
A(k) arrives -> framework waits
B(k) arrives -> node obtains { A(k), B(k) } in one read
```

- **Grouping and pairing**: All synchronized inputs declared on a node participate in one group, and every synchronized input must have a producer. Synchronized outputs supply an explicit `messageKey` (not auto-generated from persistent IDs). Each key keeps a per-port FIFO and pops one value per port to form a group; repeated keys produce successive groups without implicit deduplication.
- **Stream vs synchronized independence**: Synchronized dependencies do not govern streaming ports. Sending config before stream items does not bind which item sees which config; strict binding requires explicit references or synchronized publication after work completes.
- **Closure, failure, and early exit**: A port closes when all producers finish. If an incomplete group lacks a closed port, the runner fails immediately with the node, key, and missing ports—even while streaming ports stay open. Never substitute defaults for missing synchronized inputs. Returning early from a node closes its inbox so upstream writes fail immediately with a closed-input error rather than deadlocking on a full buffer.
- **Continuous async state loop**: Nodes maintain state in a single async flow reading unified events via `context.ReadEventsAsync()` (bound to the runner's `CancellationToken`, avoiding abandoned competing-read tasks):

```csharp
public async Task ExecuteAsync(NodeContext context, CancellationToken ct)
{
    var options = (Factor: 1, Offset: 0);
    await foreach (var input in context.ReadEventsAsync())
    {
        if (input is SynchronizedInput sync)
            options = (sync.Get<int>("factor"), sync.Get<int>("offset"));
        else if (input is StreamInput data)
        {
            var snapshot = options;
            await context.WriteAsync("result", data.Get<int>() * snapshot.Factor + snapshot.Offset, ct);
        }
    }
}
```

### Transport, fan-out, and backpressure

- Local ports use [.NET Channels](https://learn.microsoft.com/en-us/dotnet/core/extensions/channels) with per-node bounded ingress (`bufferCapacity`, default `16`); full buffers wait asynchronously and propagate backpressure upstream instead of dropping messages.
- Fan-out delivers each output sequentially to every connected downstream branch so branches never compete for a message; local branches may share read-only payload references, and a slow branch applies backpressure upstream.
- Incomplete synchronized values move out of ingress into an in-memory pending table with no count/byte budget or spill-to-disk yet; bounded ingress must not be mistaken for bounded total process memory.

## Key design trade-offs

- **Logical grouping over physical simultaneity**: Grouped delivery is enforced by port wrappers rather than wall clocks or separate uncoordinated queues.
- **Immutable snapshots for live config updates**: Replacing local state in the async loop applies updates to subsequent messages while in-flight work keeps its snapshot; finer cancellation or parallel processing is explicitly opt-in per node.
- **Observable progress without implicit ordering**: The runner emits transient `running`, `waiting-synchronization` (with key and missing ports), `synchronized`, `completed`, and `canceled` callbacks. `demo:workflow` coordinates inputs with explicit acknowledgments and establishes no cross-mode framework ordering guarantee.
- **Build/test coordination**: When `check:analyzers` and `test` run together, `mise` orders shared `.NET` output writes via [wait_for](https://mise.jdx.dev/tasks/task-configuration.html#wait-for) while `test` builds embedded Web assets via `build:web`.

## Open and target scope

Product tests cover interleaved/repeated keys, incomplete groups on closure or cancellation, port mismatches, early consumer exit, fan-out/fan-in, backpressure, failure cancellation, RSS, and HTTP. Out of scope for MVP: batch barriers, windows/watermarks, multiple synchronized groups per node, automatic key propagation, explicit absence-of-result tokens, feedback cycles, slow-branch isolation, pending-table memory budgets, and cross-device synchronized wire protocols.
