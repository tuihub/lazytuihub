using System.Text.Json;

namespace LazyTuiHub.Framework;

internal sealed record RegisteredNode(
    NodeDescriptor Descriptor,
    Func<NodeContext, CancellationToken, Task> Run,
    Func<IReadOnlyList<WirePacket>, JsonElement, CancellationToken, Task<IReadOnlyList<WirePacket>>>? InvokePacket,
    PacketExecutionMode? Mode
);
