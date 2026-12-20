using System.Text.Json;

namespace LazyTuiHub.Sdk;

public interface INodeRegistration
{
    void Register(NodeDescriptor descriptor, Func<INodeContext, CancellationToken, Task> run);

    void RegisterPacketSource(
        NodeDescriptor descriptor,
        PacketExecutionMode mode,
        Func<JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
    );

    void RegisterPacketMultiPort(
        NodeDescriptor descriptor,
        PacketExecutionMode mode,
        Func<PortPacket, JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
    );
}
