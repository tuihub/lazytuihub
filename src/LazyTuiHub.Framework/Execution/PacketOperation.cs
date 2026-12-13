using System.Text.Json;

namespace LazyTuiHub.Framework;

public static class PacketOperation
{
    public static void RegisterRepeatable<TInput, TOutput>(
        this NodeRegistration registry,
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
        this NodeRegistration registry,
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
        this NodeRegistration registry,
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
        RegisterMultiPort(
            registry,
            descriptor,
            async (portPacket, settings, token) =>
            {
                var packets = await execute((DataPacket<TInput>)portPacket.Packet, settings, token);
                return packets.Select(item => new PortPacket(output.Name, item)).ToArray();
            },
            PacketExecutionMode.Repeatable
        );
    }

    public static void RegisterRepeatableSource(
        this NodeRegistration registry,
        NodeDescriptor descriptor,
        Func<JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
    ) => RegisterSource(registry, descriptor, execute, PacketExecutionMode.Repeatable);

    public static void RegisterOwnedSource(
        this NodeRegistration registry,
        NodeDescriptor descriptor,
        Func<JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
    )
    {
        RequireOwnedResource(descriptor);
        RegisterSource(registry, descriptor, execute, PacketExecutionMode.Owned);
    }

    public static void RegisterRepeatableMultiPort(
        this NodeRegistration registry,
        NodeDescriptor descriptor,
        Func<PortPacket, JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
    ) => RegisterMultiPort(registry, descriptor, execute, PacketExecutionMode.Repeatable);

    public static void RegisterOwnedMultiPort(
        this NodeRegistration registry,
        NodeDescriptor descriptor,
        Func<PortPacket, JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
    )
    {
        RequireOwnedResource(descriptor);
        RegisterMultiPort(registry, descriptor, execute, PacketExecutionMode.Owned);
    }

    private static void RegisterSingle<TInput, TOutput>(
        NodeRegistration registry,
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
        RegisterMultiPort(
            registry,
            descriptor,
            async (portPacket, settings, token) =>
                [new PortPacket(output.Name, await execute((DataPacket<TInput>)portPacket.Packet, settings, token))],
            mode
        );
    }

    private static void RegisterSource(
        NodeRegistration registry,
        NodeDescriptor descriptor,
        Func<JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute,
        PacketExecutionMode mode
    )
    {
        if (
            descriptor.Inputs.Count != 0
            || descriptor.Outputs.Count == 0
            || descriptor.Outputs.Any(port => port.Delivery != PortDelivery.Streaming)
        )
            throw new ArgumentException(
                "A source packet operation requires zero inputs and at least one streaming output.",
                nameof(descriptor)
            );
        var outputPorts = descriptor.Outputs.ToDictionary(port => port.Name, StringComparer.Ordinal);
        registry.Register(descriptor, RunAsync, InvokeAsync, mode);

        async Task RunAsync(NodeContext context, CancellationToken token)
        {
            var results = await context.ExecutePacketAsync([], (_, settings, ct) => execute(settings, ct), token);
            foreach (var item in results)
                await context.WritePacketAsync(item.Port, item.Packet, token);
        }

        async Task<IReadOnlyList<WirePacket>> InvokeAsync(
            IReadOnlyList<WirePacket> inputs,
            JsonElement settings,
            CancellationToken token
        )
        {
            if (inputs.Count != 0)
                throw new JsonException("A source packet operation does not accept input packets.");
            var results = await execute(settings, token);
            return EncodeOutputs(outputPorts, results);
        }
    }

    private static void RegisterMultiPort(
        NodeRegistration registry,
        NodeDescriptor descriptor,
        Func<PortPacket, JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute,
        PacketExecutionMode mode
    )
    {
        if (
            descriptor.Inputs.Count == 0
            || descriptor.Inputs.Any(port => port.Delivery != PortDelivery.Streaming)
            || descriptor.Outputs.Any(port => port.Delivery != PortDelivery.Streaming)
        )
            throw new ArgumentException(
                "A packet operation requires at least one streaming input and only streaming outputs.",
                nameof(descriptor)
            );
        var inputPorts = descriptor.Inputs.ToDictionary(port => port.Name, StringComparer.Ordinal);
        var outputPorts = descriptor.Outputs.ToDictionary(port => port.Name, StringComparer.Ordinal);
        registry.Register(descriptor, RunAsync, InvokeAsync, mode);

        async Task RunAsync(NodeContext context, CancellationToken token)
        {
            await foreach (var item in context.ReadEventsAsync())
            {
                var stream = (StreamInput)item;
                var results = await context.ExecutePacketAsync(
                    [new PortPacket(stream.Port, stream.Packet)],
                    (batch, settings, ct) => execute(batch[0], settings, ct),
                    token
                );
                foreach (var result in results)
                    await context.WritePacketAsync(result.Port, result.Packet, token);
            }
        }

        async Task<IReadOnlyList<WirePacket>> InvokeAsync(
            IReadOnlyList<WirePacket> inputs,
            JsonElement settings,
            CancellationToken token
        )
        {
            if (inputs.Count != 1)
                throw new JsonException("A streaming packet operation expects one input packet.");
            var wire = inputs[0];
            if (!inputPorts.TryGetValue(wire.Port, out var inputPort))
                throw new JsonException($"Unknown input port '{wire.Port}'.");
            var decoded = PacketCodec.Decode(inputPort.DataType, wire.Packet);
            var results = await execute(new PortPacket(wire.Port, decoded), settings, token);
            return EncodeOutputs(outputPorts, results);
        }
    }

    private static void RequireOwnedResource(NodeDescriptor descriptor)
    {
        if (string.IsNullOrWhiteSpace(descriptor.RequiredResource))
            throw new ArgumentException("An owner-bound operation must declare its resource.", nameof(descriptor));
    }

    private static WirePacket[] EncodeOutputs(
        Dictionary<string, PortDescriptor> outputPorts,
        IReadOnlyList<PortPacket> outputs
    ) =>
        outputs
            .Select(item =>
            {
                if (!outputPorts.TryGetValue(item.Port, out var port))
                    throw new InvalidOperationException($"Unknown output port '{item.Port}'.");
                return new WirePacket(item.Port, PacketCodec.Encode(port.DataType, item.Packet));
            })
            .ToArray();
}
