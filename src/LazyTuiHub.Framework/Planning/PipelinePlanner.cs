using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class PipelinePlanner(NodeRegistry registry, ExecutionSnapshot snapshot, ResourceAccess? access = null)
{
    public PipelinePlan Create(
        PipelineDefinition definition,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? nodeRequirements = null
    )
    {
        if (definition.BufferCapacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(definition), "The queue capacity must be positive.");
        var nodes = definition.Nodes.ToDictionary(
            node => node.Id,
            node => PlanNode(node, nodeRequirements),
            StringComparer.Ordinal
        );
        if (nodes.Count == 0)
            throw new ArgumentException("A pipeline needs at least one node.", nameof(definition));
        ValidateNodeRequirements(nodeRequirements, nodes);
        var edges = definition.Edges.ToArray();
        if (edges.Distinct().Count() != edges.Length)
            throw new ArgumentException("A pipeline cannot contain duplicate connections.", nameof(definition));
        foreach (var edge in edges)
            ValidateConnection(edge, nodes);
        var boundaryInputs = ValidateBoundaryPorts(definition.Inputs, nodes, isInput: true);
        var boundaryOutputs = ValidateBoundaryPorts(definition.Outputs, nodes, isInput: false);
        ValidateInputProducers(nodes.Values, edges, boundaryInputs);
        ValidateAcyclic(nodes.Keys, edges);
        return new(
            definition.Name,
            nodes.Values.ToArray(),
            edges,
            definition.BufferCapacity,
            snapshot,
            boundaryInputs,
            boundaryOutputs
        );
    }

    private PlannedNode PlanNode(
        PipelineNode node,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? nodeRequirements
    )
    {
        var registration = registry.Get(node.Type);
        if (access is not null && registration.Descriptor.DataAccess is { } data)
            access.Require(data.ResolveUri(access.Space), data.Mode);
        var runRequires =
            nodeRequirements is not null && nodeRequirements.TryGetValue(node.Id, out var extra) ? extra : [];
        var requirements = (node.Requires ?? [])
            .Concat(runRequires)
            .Concat(registration.Descriptor.RequiredResource is { } resource ? [resource] : Array.Empty<string>())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return new(node, registration, snapshot.Place(node.Id, registration, requirements, access), requirements);
    }

    private static void ValidateNodeRequirements(
        IReadOnlyDictionary<string, IReadOnlyList<string>>? nodeRequirements,
        Dictionary<string, PlannedNode> nodes
    )
    {
        if (nodeRequirements is null)
            return;
        var unknown = nodeRequirements.Keys.FirstOrDefault(id => !nodes.ContainsKey(id));
        if (unknown is not null)
            throw new ArgumentException(
                $"Run requirement references unknown node '{unknown}'.",
                nameof(nodeRequirements)
            );
    }

    private static PipelinePort[] ValidateBoundaryPorts(
        IReadOnlyList<PipelinePort>? ports,
        Dictionary<string, PlannedNode> nodes,
        bool isInput
    )
    {
        var items = (ports ?? []).ToArray();
        if (items.Distinct().Count() != items.Length)
            throw new ArgumentException(
                $"A pipeline cannot declare duplicate boundary {(isInput ? "input" : "output")} ports.",
                nameof(ports)
            );
        foreach (var item in items)
        {
            if (!nodes.TryGetValue(item.Node, out var planned))
                throw new ArgumentException($"Boundary port references unknown node '{item.Node}'.", nameof(ports));
            var candidates = isInput ? planned.Descriptor.Inputs : planned.Descriptor.Outputs;
            var descriptor = candidates.SingleOrDefault(port =>
                string.Equals(port.Name, item.Port, StringComparison.Ordinal)
            );
            if (descriptor is null || descriptor.Delivery != PortDelivery.Streaming)
                throw new ArgumentException(
                    $"Boundary {(isInput ? "input" : "output")} '{item.Node}.{item.Port}' must reference a streaming port.",
                    nameof(ports)
                );
        }
        return items;
    }

    private static void ValidateInputProducers(
        IEnumerable<PlannedNode> nodes,
        PipelineEdge[] edges,
        PipelinePort[] boundaryInputs
    )
    {
        var exposed = boundaryInputs.ToHashSet();
        foreach (var node in nodes)
        {
            var missing = node.Descriptor.Inputs.FirstOrDefault(port =>
                !exposed.Contains(new(node.Definition.Id, port.Name))
                && !edges.Any(edge =>
                    string.Equals(edge.Target, node.Definition.Id, StringComparison.Ordinal)
                    && string.Equals(edge.TargetPort, port.Name, StringComparison.Ordinal)
                )
            );
            if (missing is not null)
                throw new ArgumentException(
                    $"Input '{node.Definition.Id}.{missing.Name}' has no producer.",
                    nameof(nodes)
                );
        }
    }

    private static void ValidateConnection(PipelineEdge edge, Dictionary<string, PlannedNode> nodes)
    {
        if (!nodes.TryGetValue(edge.Source, out var source) || !nodes.TryGetValue(edge.Target, out var target))
            throw new ArgumentException($"Unknown endpoint: {edge.Source} -> {edge.Target}.", nameof(edge));
        var output = source.Descriptor.Outputs.SingleOrDefault(port =>
            string.Equals(port.Name, edge.SourcePort, StringComparison.Ordinal)
        );
        var input = target.Descriptor.Inputs.SingleOrDefault(port =>
            string.Equals(port.Name, edge.TargetPort, StringComparison.Ordinal)
        );
        if (output is null || input is null || output.DataType != input.DataType || output.Delivery != input.Delivery)
            throw new ArgumentException(
                $"Incompatible connection: {edge.Source}.{edge.SourcePort} -> {edge.Target}.{edge.TargetPort}.",
                nameof(edge)
            );
    }

    private static void ValidateAcyclic(IEnumerable<string> ids, PipelineEdge[] edges)
    {
        var incoming = ids.ToDictionary(
            id => id,
            id => edges.Count(edge => string.Equals(edge.Target, id, StringComparison.Ordinal)),
            StringComparer.Ordinal
        );
        var ready = new Queue<string>(incoming.Where(pair => pair.Value == 0).Select(pair => pair.Key));
        var visited = 0;
        while (ready.TryDequeue(out var id))
        {
            visited++;
            foreach (
                var target in edges
                    .Where(edge => string.Equals(edge.Source, id, StringComparison.Ordinal))
                    .Select(edge => edge.Target)
            )
                if (--incoming[target] == 0)
                    ready.Enqueue(target);
        }
        if (visited != incoming.Count)
            throw new ArgumentException("The local executor currently requires a DAG.", nameof(edges));
    }
}
