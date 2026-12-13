using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;

namespace LazyTuiHub.Sdk;

public static class StreamWorkflow
{
    public static PipelineDefinition Chain(
        string name,
        IReadOnlyList<PipelineNode> nodes,
        bool boundaryInput = false,
        bool boundaryOutput = true
    )
    {
        var steps = nodes.ToArray();
        var edges = steps
            .Zip(steps.Skip(1), (source, target) =>
                new PipelineEdge(source.Id, StreamNodes.Output, target.Id, StreamNodes.Input)
            )
            .ToArray();
        IReadOnlyList<PipelinePort>? inputs =
            boundaryInput && steps.Length > 0 ? [new(steps[0].Id, StreamNodes.Input)] : null;
        IReadOnlyList<PipelinePort>? outputs =
            boundaryOutput && steps.Length > 0 ? [new(steps[^1].Id, StreamNodes.Output)] : null;
        return new(name, steps, edges, Inputs: inputs, Outputs: outputs);
    }
}
