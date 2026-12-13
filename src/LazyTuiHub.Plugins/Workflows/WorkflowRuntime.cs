using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

public sealed class WorkflowRuntime : IWorkflowExecutor
{
    private readonly Dictionary<string, PipelineDefinition> pipelines = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> owners = new(StringComparer.Ordinal);
    private readonly Func<string, string?> retainedOwner;
    private readonly ResourceAccess access;
    private readonly AsyncLocal<List<WorkflowExecutionTraceRecord>?> activeTraceSink = new();

    internal WorkflowRuntime(Func<string, string?> retainedOwner, ResourceAccess access)
    {
        this.retainedOwner = retainedOwner;
        this.access = access;
        Runner = new(Registry, access: access);
    }

    public NodeRegistry Registry { get; } = new();
    public PipelineRunner Runner { get; private set; }

    internal void PlaceOn(ExecutionTopology topology) => Runner = new(Registry, topology, access);

    public IReadOnlyList<PipelineDefinition> List() =>
        pipelines.Values.OrderBy(definition => definition.Name, StringComparer.Ordinal).ToArray();

    public PipelineDefinition Get(string name) =>
        pipelines.TryGetValue(name, out var definition)
            ? definition
            : throw new KeyNotFoundException($"Pipeline not found: {name}.");

    internal void Register(string pluginId, NodeRegistry nodes)
    {
        Registry.Import(nodes);
        foreach (var descriptor in nodes.Descriptors)
            owners.Add(descriptor.Type, pluginId);
    }

    public void Register(PipelineDefinition definition, bool replace = true, string? defaultPluginId = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(definition.Name))
            throw new ArgumentException("Workflow name cannot be empty.", nameof(definition));
        if (!replace && pipelines.ContainsKey(definition.Name))
            throw new InvalidOperationException($"Workflow already registered: {definition.Name}.");
        pipelines[definition.Name] = definition with
        {
            Nodes = definition
                .Nodes.Select(node => node with { PluginId = node.PluginId ?? Owner(node.Type) ?? defaultPluginId })
                .ToArray(),
        };
    }

    public Task<WorkflowDescription> DescribeAsync(PipelineDefinition definition, CancellationToken token) =>
        DescribeAsync(definition, null, enforceAccess: false, token);

    public Task<WorkflowDescription> DescribeAsync(
        PipelineDefinition definition,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? nodeRequirements,
        CancellationToken token
    ) => DescribeAsync(definition, nodeRequirements, enforceAccess: false, token);

    public async Task<WorkflowDescription> DescribeAsync(
        PipelineDefinition definition,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? nodeRequirements,
        bool enforceAccess,
        CancellationToken token
    )
    {
        var available = Registry.Descriptors.Select(node => node.Type).ToHashSet(StringComparer.Ordinal);
        var problems = new List<WorkflowProblem>();
        foreach (var node in definition.Nodes)
        {
            var owner = node.PluginId ?? Owner(node.Type);
            if (!available.Contains(node.Type))
                problems.Add(new(node.Id, node.Type, owner, "Node implementation is unavailable."));
            else if (
                node.PluginId is not null
                && !string.Equals(node.PluginId, owners[node.Type], StringComparison.Ordinal)
            )
                problems.Add(new(node.Id, node.Type, owner, "Loaded implementation belongs to a different plugin."));
        }
        PipelinePlan? plan = null;
        if (problems.Count == 0)
        {
            try
            {
                plan = await Runner.CreatePlanAsync(definition, nodeRequirements, enforceAccess, token);
            }
            catch (Exception error)
                when (error is ArgumentException
                    || error is InvalidOperationException and not (AccessDeniedException or AccessRequiredException)
                )
            {
                problems.Add(new(null, null, null, error.Message));
            }
        }
        return new(definition, problems) { Plan = plan };
    }

    public IDisposable CaptureTraces(out IReadOnlyList<WorkflowExecutionTraceRecord> traces)
    {
        var list = new List<WorkflowExecutionTraceRecord>();
        traces = list;
        var previous = activeTraceSink.Value;
        activeTraceSink.Value = list;
        return new TraceCaptureScope(this, previous);
    }

    public async Task RunAsync(
        string name,
        PipelineContext? context = null,
        CancellationToken cancellationToken = default
    )
    {
        var description = await DescribeAsync(
            Get(name),
            context?.NodeRequirements,
            enforceAccess: true,
            cancellationToken
        );
        var plan = description.ExecutablePlan();
        if (activeTraceSink.Value is not { } sink)
        {
            await Runner.RunAsync(plan, context, cancellationToken);
            return;
        }

        await RunTracedAsync(description, plan, context, sink, cancellationToken);
    }

    private async Task RunTracedAsync(
        WorkflowDescription description,
        PipelinePlan plan,
        PipelineContext? context,
        List<WorkflowExecutionTraceRecord> sink,
        CancellationToken cancellationToken
    )
    {
        var capturedOutputs = new List<DataPacket>();
        var capturedProgress = new List<NodeProgress>();
        var originalOutput = context?.Output;
        var originalProgress = context?.Progress;
        var tracedContext = (context ?? new PipelineContext()) with
        {
            Output = async (packet, ct) =>
            {
                lock (capturedOutputs)
                    capturedOutputs.Add(packet);
                if (originalOutput is not null)
                    await originalOutput(packet, ct);
            },
            Progress = item =>
            {
                lock (capturedProgress)
                    capturedProgress.Add(item);
                originalProgress?.Invoke(item);
            },
        };
        try
        {
            await Runner.RunAsync(plan, tracedContext, cancellationToken);
        }
        finally
        {
            DataPacket[] outputsSnapshot;
            NodeProgress[] progressSnapshot;
            lock (capturedOutputs)
                outputsSnapshot = [.. capturedOutputs];
            lock (capturedProgress)
                progressSnapshot = [.. capturedProgress];
            lock (sink)
                sink.Add(new(description, outputsSnapshot, progressSnapshot));
        }
    }

    public string? OwnerOf(string type) => Owner(type);

    private string? Owner(string type) => owners.GetValueOrDefault(type) ?? retainedOwner(type);

    private sealed class TraceCaptureScope(WorkflowRuntime owner, List<WorkflowExecutionTraceRecord>? previous)
        : IDisposable
    {
        public void Dispose() => owner.activeTraceSink.Value = previous;
    }
}
