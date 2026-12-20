using System.Text.Json;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class NodeContext : INodeContext
{
    private readonly Func<string, DataPacket, string?, CancellationToken, ValueTask> publish;
    private readonly Dictionary<string, PortDescriptor> inputPorts;
    private readonly Dictionary<string, PortDescriptor> outputs;
    private readonly IAsyncEnumerable<NodeInput> input;
    private readonly PlannedNode planned;

    private readonly ExecutionSnapshot inventory;
    private readonly ResourceAccess? access;

    internal NodeContext(
        PlannedNode node,
        PipelineContext run,
        IAsyncEnumerable<NodeInput> input,
        Func<string, DataPacket, string?, CancellationToken, ValueTask> publish,
        ExecutionSnapshot inventory,
        ResourceAccess? access
    )
    {
        planned = node;
        this.inventory = inventory;
        this.access = access;
        Node = node.Definition;
        Run = run;
        this.input = input;
        this.publish = publish;
        inputPorts = node.Descriptor.Inputs.ToDictionary(port => port.Name, StringComparer.Ordinal);
        outputs = node.Descriptor.Outputs.ToDictionary(port => port.Name, StringComparer.Ordinal);
    }

    public PipelineNode Node { get; }
    public PipelineContext Run { get; }

    public IAsyncEnumerable<NodeInput> ReadEventsAsync() => input;

    internal async Task<IReadOnlyList<PortPacket>> ExecutePacketAsync(
        IReadOnlyList<PortPacket> batch,
        Func<IReadOnlyList<PortPacket>, JsonElement, CancellationToken, Task<IReadOnlyList<PortPacket>>> execute,
        CancellationToken token
    )
    {
        IReadOnlyList<WirePacket>? wireInputs = null;
        var failures = new List<string>();
        var reference = batch.Count > 0 ? batch[0].Packet.Reference : null;
        foreach (var target in planned.Targets)
        {
            token.ThrowIfCancellationRequested();
            if (!AuthorizeAttempt(target))
            {
                Report("denied", target.Instance, "The device-use grant is unavailable.");
                continue;
            }
            Report("attempt", target.Instance);
            try
            {
                IReadOnlyList<PortPacket> result;
                if (target.Peer is null)
                    result = await execute(batch, Node.Settings, token);
                else
                {
                    wireInputs ??= EncodeInputs(batch);
                    var wireOutputs = await target.Peer.InvokeAsync(
                        target.Instance,
                        Node.Type,
                        planned.Requirements,
                        planned.Registration.Mode!.Value,
                        Node.Settings,
                        wireInputs,
                        token
                    );
                    result = DecodeOutputs(wireOutputs);
                }
                Report("delivered", target.Instance);
                return result;
            }
            catch (InstanceUnavailableException error)
            {
                token.ThrowIfCancellationRequested();
                if (planned.Registration.Mode == PacketExecutionMode.Owned)
                {
                    Report("unconfirmed", target.Instance, error.Message);
                    throw new UnconfirmedExecutionException(
                        $"No response confirming '{Node.Type}' on {target.Instance}. Its outcome is unknown. {error.Message}",
                        error
                    );
                }
                Report("unavailable", target.Instance, error.Message);
                failures.Add($"{target.Instance}: {error.Message}");
            }
            catch (PacketRejectedException error)
            {
                Report("rejected", target.Instance, error.Message);
                throw new PacketRejectedException($"'{Node.Type}' on {target.Instance}: {error.Message}", error);
            }
        }
        token.ThrowIfCancellationRequested();
        if (failures.Count == 0)
            throw new AccessDeniedException();
        throw new InstanceUnavailableException(
            $"No instance completed '{Node.Type}'. {string.Join("; ", failures)} {inventory.Diagnostics()}"
        );

        void Report(string state, string instance, string? detail = null) =>
            Run.Progress?.Invoke(new(Node.Id, state, Instance: instance, Detail: detail, Reference: reference));
    }

    private WirePacket[] EncodeInputs(IReadOnlyList<PortPacket> batch)
    {
        var encoded = new WirePacket[batch.Count];
        for (var i = 0; i < batch.Count; i++)
        {
            var item = batch[i];
            if (!inputPorts.TryGetValue(item.Port, out var port))
                throw new ArgumentException($"Unknown input port '{item.Port}'.", nameof(batch));
            encoded[i] = new WirePacket(item.Port, PacketCodec.Encode(port.DataType, item.Packet));
        }
        return encoded;
    }

    private PortPacket[] DecodeOutputs(IReadOnlyList<WirePacket> wireOutputs)
    {
        var decoded = new PortPacket[wireOutputs.Count];
        for (var i = 0; i < wireOutputs.Count; i++)
        {
            var item = wireOutputs[i];
            if (!outputs.TryGetValue(item.Port, out var port))
                throw new PacketRejectedException(
                    $"Unknown output port '{item.Port}' returned by '{Node.Type}'.",
                    new InvalidDataException($"Port '{item.Port}' is undeclared.")
                );
            decoded[i] = new PortPacket(item.Port, PacketCodec.Decode(port.DataType, item.Packet));
        }
        return decoded;
    }

    private bool AuthorizeAttempt(ExecutionTarget target)
    {
        if (access is null)
            return true;
        if (planned.Descriptor.DataAccess is { } data)
            access.Require(data.ResolveUri(access.Space), data.Mode);
        return planned.Registration.Mode != PacketExecutionMode.Repeatable
            || access.Allows(ResourceUri.DeviceJobs(target.Instance), AccessMode.Write);
    }

    public ValueTask WriteAsync<T>(
        string port,
        T value,
        CancellationToken cancellationToken,
        DataReference? reference = null,
        string? messageKey = null
    )
        where T : notnull
    {
        var descriptor = outputs[port];
        if (descriptor.DataType != typeof(T))
            throw new ArgumentException(
                $"Output '{port}' declares {descriptor.DataType}, not {typeof(T)}.",
                nameof(value)
            );
        if ((descriptor.Delivery == PortDelivery.Synchronized) != (messageKey is not null))
            throw new ArgumentException(
                $"Output '{port}' requires a key exactly when synchronized.",
                nameof(messageKey)
            );
        return publish(port, new DataPacket<T>(value, reference), messageKey, cancellationToken);
    }

    public ValueTask WritePacketAsync(
        string port,
        DataPacket packet,
        CancellationToken cancellationToken,
        string? messageKey = null
    )
    {
        ArgumentNullException.ThrowIfNull(packet);
        if (!outputs.TryGetValue(port, out var descriptor))
            throw new ArgumentException($"Unknown output port '{port}'.", nameof(port));
        if (!descriptor.DataType.IsInstanceOfType(packet.Payload))
            throw new ArgumentException(
                $"Output '{port}' declares {descriptor.DataType}, not {packet.Payload.GetType()}.",
                nameof(packet)
            );
        if ((descriptor.Delivery == PortDelivery.Synchronized) != (messageKey is not null))
            throw new ArgumentException(
                $"Output '{port}' requires a key exactly when synchronized.",
                nameof(messageKey)
            );
        return publish(port, packet, messageKey, cancellationToken);
    }
}
