using System.Text.Json;

namespace LazyTuiHub.Sdk;

public static class PacketOperation
{
    public static void RegisterRepeatable<TInput, TOutput>(
        this INodeRegistration registry,
        NodeDescriptor descriptor,
        Func<TInput, JsonElement, CancellationToken, Task<TOutput>> execute
    )
        where TInput : notnull
        where TOutput : notnull =>
        RegisterSingle<TInput, TOutput>(
            registry,
            descriptor,
            async (packet, settings, token) => new(await execute(packet.Value, settings, token), packet.Reference),
            PacketExecutionMode.Repeatable
        );

    public static void RegisterOwned<TInput, TOutput>(
        this INodeRegistration registry,
        NodeDescriptor descriptor,
        Func<DataPacket<TInput>, JsonElement, CancellationToken, Task<DataPacket<TOutput>>> execute
    )
        where TInput : notnull
        where TOutput : notnull
    {
        RequireOwnedResource(descriptor);
        RegisterSingle(registry, descriptor, execute, PacketExecutionMode.Owned);
    }

    public static void RegisterRepeatableStream<TInput, TOutput>(
        this INodeRegistration registry,
        NodeDescriptor descriptor,
        Func<DataPacket<TInput>, JsonElement, CancellationToken, Task<IReadOnlyList<DataPacket<TOutput>>>> execute
    )
        where TInput : notnull
        where TOutput : notnull
    {
        if (
            descriptor.Inputs is not [{ Delivery: PortDelivery.Streaming } input]
            || input.DataType != typeof(TInput)
            || descriptor.Outputs is not [{ Delivery: PortDelivery.Streaming } output]
            || output.DataType != typeof(TOutput)
        )
            throw new ArgumentException(
                "A stream packet operation requires one matching stream input and output.",
                nameof(descriptor)
            );
        registry.RegisterPacketMultiPort(
            descriptor,
            PacketExecutionMode.Repeatable,
            async (portPacket, settings, token) =>
            {
                var packets = await execute((DataPacket<TInput>)portPacket.Packet, settings, token);
                return packets.Select(item => new PortPacket(output.Name, item)).ToArray();
            }
        );
    }

    public static void RegisterRepeatableSource(
        this INodeRegistration registry,
        NodeDescriptor descriptor,
        Func<JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
    ) => registry.RegisterPacketSource(descriptor, PacketExecutionMode.Repeatable, execute);

    public static void RegisterOwnedSource(
        this INodeRegistration registry,
        NodeDescriptor descriptor,
        Func<JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
    )
    {
        RequireOwnedResource(descriptor);
        registry.RegisterPacketSource(descriptor, PacketExecutionMode.Owned, execute);
    }

    public static void RegisterRepeatableMultiPort(
        this INodeRegistration registry,
        NodeDescriptor descriptor,
        Func<PortPacket, JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
    ) => registry.RegisterPacketMultiPort(descriptor, PacketExecutionMode.Repeatable, execute);

    public static void RegisterOwnedMultiPort(
        this INodeRegistration registry,
        NodeDescriptor descriptor,
        Func<PortPacket, JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
    )
    {
        RequireOwnedResource(descriptor);
        registry.RegisterPacketMultiPort(descriptor, PacketExecutionMode.Owned, execute);
    }

    private static void RegisterSingle<TInput, TOutput>(
        INodeRegistration registry,
        NodeDescriptor descriptor,
        Func<DataPacket<TInput>, JsonElement, CancellationToken, Task<DataPacket<TOutput>>> execute,
        PacketExecutionMode mode
    )
        where TInput : notnull
        where TOutput : notnull
    {
        if (
            descriptor.Inputs is not [{ Delivery: PortDelivery.Streaming } input]
            || input.DataType != typeof(TInput)
            || descriptor.Outputs is not [{ Delivery: PortDelivery.Streaming } output]
            || output.DataType != typeof(TOutput)
        )
            throw new ArgumentException(
                "A packet operation requires one matching stream input and output.",
                nameof(descriptor)
            );
        registry.RegisterPacketMultiPort(descriptor, mode, async (portPacket, settings, token) =>
            [new PortPacket(output.Name, await execute((DataPacket<TInput>)portPacket.Packet, settings, token))]
        );
    }

    private static void RequireOwnedResource(NodeDescriptor descriptor)
    {
        if (string.IsNullOrWhiteSpace(descriptor.RequiredResource))
            throw new ArgumentException("An owner-bound operation must declare its resource.", nameof(descriptor));
    }
}
