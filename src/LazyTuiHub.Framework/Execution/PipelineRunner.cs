using System.Runtime.ExceptionServices;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class PipelineRunner(
    NodeRegistry registry,
    ExecutionTopology? topology = null,
    ResourceAccess? access = null
)
{
    public Task<PipelinePlan> CreatePlanAsync(PipelineDefinition definition, CancellationToken token = default) =>
        CreatePlanAsync(definition, null, enforceAccess: true, token);

    public Task<PipelinePlan> CreatePlanAsync(
        PipelineDefinition definition,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? nodeRequirements,
        CancellationToken token = default
    ) => CreatePlanAsync(definition, nodeRequirements, enforceAccess: true, token);

    public async Task<PipelinePlan> CreatePlanAsync(
        PipelineDefinition definition,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? nodeRequirements,
        bool enforceAccess,
        CancellationToken token = default
    )
    {
        token.ThrowIfCancellationRequested();
        var instances = topology ?? ExecutionTopology.Standalone;
        var inventory = definition.Nodes.Any(node => registry.Get(node.Type).InvokePacket is not null)
            ? await instances.InspectAsync(token)
            : instances.LocalInventory;
        return new PipelinePlanner(registry, inventory, enforceAccess ? access : null).Create(
            definition,
            nodeRequirements
        );
    }

    public async Task RunAsync(
        PipelineDefinition definition,
        PipelineContext? context = null,
        CancellationToken cancellationToken = default
    ) =>
        await RunAsync(
            await CreatePlanAsync(definition, context?.NodeRequirements, cancellationToken),
            context,
            cancellationToken
        );

    public async Task RunAsync(
        PipelinePlan plan,
        PipelineContext? context = null,
        CancellationToken cancellationToken = default
    )
    {
        var run = context ?? new();
        var boundaryBatches = ResolveBoundaryInputs(plan, run);
        var boundaryOutputs = plan.Outputs.ToHashSet();
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var inboxes = plan.Nodes.ToDictionary(
            node => node.Definition.Id,
            node => new NodeInbox(node, plan, run.Progress),
            StringComparer.Ordinal
        );
        var failure = new FailureBox();
        var stopToken = stopping.Token;
        Func<Task> cancel = stopping.CancelAsync;
        var tasks = plan
            .Nodes.Select(node =>
                Task.Run(
                    () => ExecuteNodeAsync(node, plan, run, inboxes, boundaryOutputs, cancel, failure, stopToken),
                    CancellationToken.None
                )
            )
            .ToList();
        foreach (var (port, packets) in boundaryBatches)
            tasks.Add(
                Task.Run(
                    () => FeedBoundaryPortAsync(port, packets, inboxes, cancel, failure, stopToken),
                    CancellationToken.None
                )
            );
        await Task.WhenAll(tasks);
        if (failure.Error is not null)
            ExceptionDispatchInfo.Capture(failure.Error).Throw();
        cancellationToken.ThrowIfCancellationRequested();
    }

    private static async Task FeedBoundaryPortAsync(
        PipelinePort port,
        IReadOnlyList<DataPacket> packets,
        Dictionary<string, NodeInbox> inboxes,
        Func<Task> cancel,
        FailureBox failure,
        CancellationToken stopToken
    )
    {
        try
        {
            foreach (var packet in packets)
            {
                stopToken.ThrowIfCancellationRequested();
                await inboxes[port.Node].WriteAsync(port.Port, packet, null, stopToken);
            }
            await inboxes[port.Node].CompleteAsync(port.Port, stopToken);
        }
        catch (OperationCanceledException) when (stopToken.IsCancellationRequested)
        {
            // Pipeline stopping.
        }
        catch (Exception error)
        {
            failure.Record(error);
            await cancel();
        }
    }

    private async Task ExecuteNodeAsync(
        PlannedNode node,
        PipelinePlan plan,
        PipelineContext run,
        Dictionary<string, NodeInbox> inboxes,
        HashSet<PipelinePort> boundaryOutputs,
        Func<Task> cancel,
        FailureBox failure,
        CancellationToken stopToken
    )
    {
        var outgoing = plan
            .Connections.Where(edge => string.Equals(edge.Source, node.Definition.Id, StringComparison.Ordinal))
            .ToArray();
        try
        {
            stopToken.ThrowIfCancellationRequested();
            var placement = node.Candidates.Count == 1 ? node.Instance : null;
            run.Progress?.Invoke(new(node.Definition.Id, "running", Instance: placement));
            var inputs = inboxes[node.Definition.Id].ReadAsync(stopToken);
            var nodeContext = new NodeContext(node, run, inputs, PublishAsync, plan.Inventory, access);
            await node.Registration.Run(nodeContext, stopToken);
            inboxes[node.Definition.Id].Stop();
            foreach (var edge in outgoing)
                await inboxes[edge.Target].CompleteAsync(edge.TargetPort, stopToken);
            run.Progress?.Invoke(new(node.Definition.Id, "completed", Instance: placement));
        }
        catch (OperationCanceledException) when (stopToken.IsCancellationRequested)
        {
            run.Progress?.Invoke(new(node.Definition.Id, "canceled"));
        }
        catch (Exception error)
        {
            failure.Record(new PipelineExecutionException(node.Definition.Id, error));
            await cancel();
        }

        async ValueTask PublishAsync(string port, DataPacket packet, string? key, CancellationToken token)
        {
            foreach (var edge in outgoing.Where(edge => string.Equals(edge.SourcePort, port, StringComparison.Ordinal)))
                await inboxes[edge.Target].WriteAsync(edge.TargetPort, packet, key, token);
            if (key is null && run.Output is not null && boundaryOutputs.Contains(new(node.Definition.Id, port)))
                await run.Output(packet, token);
        }
    }

    private static (PipelinePort Port, IReadOnlyList<DataPacket> Packets)[] ResolveBoundaryInputs(
        PipelinePlan plan,
        PipelineContext run
    )
    {
        var declared = plan.Inputs.ToHashSet();
        if (run.BoundaryInputs is not null)
        {
            var unknown = run.BoundaryInputs.Keys.FirstOrDefault(port => !declared.Contains(port));
            if (unknown is not null)
                throw new ArgumentException(
                    $"Unknown boundary input port '{unknown.Node}.{unknown.Port}'.",
                    nameof(run)
                );
        }
        var nodesById = plan.Nodes.ToDictionary(node => node.Definition.Id, StringComparer.Ordinal);
        return plan
            .Inputs.Select(port =>
            {
                var descriptor = nodesById[port.Node]
                    .Descriptor.Inputs.Single(item => string.Equals(item.Name, port.Port, StringComparison.Ordinal));
                var packets = ResolvePacketsForPort(port, descriptor, plan.Inputs.Count, run);
                return (port, packets);
            })
            .ToArray();
    }

    private static IReadOnlyList<DataPacket> ResolvePacketsForPort(
        PipelinePort port,
        PortDescriptor descriptor,
        int boundaryInputCount,
        PipelineContext run
    )
    {
        if (run.BoundaryInputs is not null)
        {
            if (!run.BoundaryInputs.TryGetValue(port, out var explicitPackets))
                return [];
            return ValidatePackets(port, descriptor.DataType, explicitPackets);
        }
        if (run.Input is null || boundaryInputCount != 1)
            return [];
        if (run.Input is DataPacket singlePacket)
            return ValidatePackets(port, descriptor.DataType, [singlePacket]);
        if (run.Input is IEnumerable<DataPacket> packetStream)
            return ValidatePackets(port, descriptor.DataType, packetStream.ToArray());
        if (descriptor.DataType.IsInstanceOfType(run.Input))
            return [PacketCodec.CreatePacket(descriptor.DataType, run.Input)];
        throw new ArgumentException(
            $"Boundary input '{port.Node}.{port.Port}' expects {descriptor.DataType}, not {run.Input.GetType()}.",
            nameof(run)
        );
    }

    private static IReadOnlyList<DataPacket> ValidatePackets(
        PipelinePort port,
        Type expectedType,
        IReadOnlyList<DataPacket> packets
    )
    {
        var invalid = packets.FirstOrDefault(packet => !expectedType.IsInstanceOfType(packet.Payload));
        if (invalid is not null)
            throw new ArgumentException(
                $"Boundary input '{port.Node}.{port.Port}' expects {expectedType}, not {invalid.Payload.GetType()}.",
                nameof(packets)
            );
        return packets;
    }

    private sealed class FailureBox
    {
        private Exception? error;
        public Exception? Error => Volatile.Read(ref error);

        public void Record(Exception candidate) => Interlocked.CompareExchange(ref error, candidate, null);
    }
}
