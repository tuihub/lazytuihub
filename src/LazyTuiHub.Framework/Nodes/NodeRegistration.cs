using System.Text.Json;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class NodeRegistration : INodeRegistration
{
    private readonly Dictionary<string, RegisteredNode> nodes;

    internal NodeRegistration(Dictionary<string, RegisteredNode> nodes) => this.nodes = nodes;

    public void Register(NodeDescriptor descriptor, Func<INodeContext, CancellationToken, Task> run) =>
        Register(descriptor, run, null);

    public void RegisterPacketSource(
        NodeDescriptor descriptor,
        PacketExecutionMode mode,
        Func<JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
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
        Register(descriptor, RunAsync, InvokeAsync, mode);

        async Task RunAsync(INodeContext context, CancellationToken token)
        {
            var nodeContext = (NodeContext)context;
            var results = await nodeContext.ExecutePacketAsync([], (_, settings, ct) => execute(settings, ct), token);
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

    public void RegisterPacketMultiPort(
        NodeDescriptor descriptor,
        PacketExecutionMode mode,
        Func<PortPacket, JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute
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
        Register(descriptor, RunAsync, InvokeAsync, mode);

        async Task RunAsync(INodeContext context, CancellationToken token)
        {
            var nodeContext = (NodeContext)context;
            await foreach (var item in context.ReadEventsAsync())
            {
                var stream = (StreamInput)item;
                var results = await nodeContext.ExecutePacketAsync(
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

    internal void Register(
        NodeDescriptor descriptor,
        Func<INodeContext, CancellationToken, Task> run,
        Func<IReadOnlyList<WirePacket>, JsonElement, CancellationToken, Task<IReadOnlyList<WirePacket>>>? invokePacket,
        PacketExecutionMode? mode = null
    )
    {
        _ = descriptor.Inputs.ToDictionary(port => port.Name, StringComparer.Ordinal);
        _ = descriptor.Outputs.ToDictionary(port => port.Name, StringComparer.Ordinal);
        var snapshot = descriptor with
        {
            Inputs = Array.AsReadOnly(descriptor.Inputs.ToArray()),
            Outputs = Array.AsReadOnly(descriptor.Outputs.ToArray()),
        };
        if (!nodes.TryAdd(descriptor.Type, new(snapshot, run, invokePacket, mode)))
            throw new ArgumentException($"Node type already registered: {descriptor.Type}.", nameof(descriptor));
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
