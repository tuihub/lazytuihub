using System.Text.Json;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

internal sealed record RegisteredNode(
    NodeDescriptor Descriptor,
    Func<INodeContext, CancellationToken, Task> Run,
    Func<IReadOnlyList<WirePacket>, JsonElement, CancellationToken, Task<IReadOnlyList<WirePacket>>>? InvokePacket,
    PacketExecutionMode? Mode
);
