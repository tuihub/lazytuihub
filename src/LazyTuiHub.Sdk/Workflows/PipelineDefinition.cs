namespace LazyTuiHub.Sdk;

public sealed record PipelineDefinition(
    string Name,
    IReadOnlyList<PipelineNode> Nodes,
    IReadOnlyList<PipelineEdge> Edges,
    int BufferCapacity = 16,
    IReadOnlyList<PipelinePort>? Inputs = null,
    IReadOnlyList<PipelinePort>? Outputs = null
);
