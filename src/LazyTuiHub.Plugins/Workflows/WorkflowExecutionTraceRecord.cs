using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

public sealed record WorkflowExecutionTraceRecord(
    WorkflowDescription Description,
    IReadOnlyList<DataPacket> Outputs,
    IReadOnlyList<NodeProgress> Progress
);
