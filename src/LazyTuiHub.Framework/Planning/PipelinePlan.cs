using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class PipelinePlan
{
    internal PipelinePlan(
        string name,
        PlannedNode[] nodes,
        PipelineEdge[] connections,
        int bufferCapacity,
        ExecutionSnapshot snapshot,
        PipelinePort[]? inputs = null,
        PipelinePort[]? outputs = null
    )
    {
        Name = name;
        Inventory = snapshot;
        Nodes = Array.AsReadOnly(nodes);
        Connections = Array.AsReadOnly(connections);
        BufferCapacity = bufferCapacity;
        Inputs = Array.AsReadOnly(inputs ?? []);
        Outputs = Array.AsReadOnly(outputs ?? []);
    }

    public ExecutionSnapshot Inventory { get; }
    public string Name { get; }
    public IReadOnlyList<PlannedNode> Nodes { get; }
    public IReadOnlyList<PipelineEdge> Connections { get; }
    public int BufferCapacity { get; }
    public IReadOnlyList<PipelinePort> Inputs { get; }
    public IReadOnlyList<PipelinePort> Outputs { get; }
}
