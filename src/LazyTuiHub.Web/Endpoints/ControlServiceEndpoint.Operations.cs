using System.Text.Json;
using Google.Protobuf.Collections;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Control.V1;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Web.Endpoints;

internal sealed partial class ControlServiceEndpoint
{
    private const string PluginsChangedEvent = "plugins.changed";

    public override Task<InspectWorkflowCatalogResponse> InspectWorkflowCatalog(
        InspectWorkflowCatalogRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                RequireOperationsWrite();
                var response = new InspectWorkflowCatalogResponse();
                response.Nodes.AddRange(
                    workflows
                        .Registry.Descriptors.OrderBy(descriptor => descriptor.Type, StringComparer.Ordinal)
                        .Select(descriptor =>
                            ControlProtoMappers.ToNodeDescriptor(descriptor, workflows.OwnerOf(descriptor.Type))
                        )
                );
                var descriptions = await Task.WhenAll(
                    workflows
                        .List()
                        .Select(definition => workflows.DescribeAsync(definition, context.CancellationToken))
                );
                response.Workflows.AddRange(descriptions.Select(ControlProtoMappers.ToWorkflowOverview));
                return response;
            },
            logger
        );

    public override Task<InspectWorkflowResponse> InspectWorkflow(
        InspectWorkflowRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                RequireOperationsWrite();
                var name = ParseWorkflowName(request.Workflow);
                var description = await workflows.DescribeAsync(workflows.Get(name), context.CancellationToken);
                return new InspectWorkflowResponse { Workflow = ControlProtoMappers.ToWorkflowOverview(description) };
            },
            logger
        );

    public override Task<ExecuteWorkflowResponse> ExecuteWorkflow(
        ExecuteWorkflowRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                RequireOperationsWrite();
                var name = ParseWorkflowName(request.Workflow);
                var description = await workflows.DescribeAsync(
                    workflows.Get(name),
                    null,
                    enforceAccess: true,
                    context.CancellationToken
                );
                var plan = description.ExecutablePlan();
                var boundaryInputs = ParseBoundaryInputs(plan, request.BoundaryInputs);
                var response = new ExecuteWorkflowResponse { Workflow = name };
                await workflows.Runner.RunAsync(
                    plan,
                    new(
                        Output: (packet, ct) =>
                        {
                            ct.ThrowIfCancellationRequested();
                            response.Outputs.Add(ControlProtoMappers.ToWorkflowOutput(packet));
                            return ValueTask.CompletedTask;
                        },
                        Continuous: false,
                        Progress: item => response.Progress.Add(ControlProtoMappers.ToNodeProgress(item)),
                        BoundaryInputs: boundaryInputs
                    ),
                    context.CancellationToken
                );
                broadcaster.Publish("host", "workflows.executed", new { name, outputCount = response.Outputs.Count });
                return response;
            },
            logger
        );

    public override Task<InspectPluginCatalogResponse> InspectPluginCatalog(
        InspectPluginCatalogRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                RequireOperationsWrite();
                var response = new InspectPluginCatalogResponse
                {
                    DiscoveryError = plugins.DiscoveryError ?? string.Empty,
                };
                response.Plugins.AddRange(plugins.List().Select(ControlProtoMappers.ToPluginRecordView));
                var tasks = await plugins.Tasks.ListAsync(context.CancellationToken);
                response.Tasks.AddRange(tasks.Select(ControlProtoMappers.ToPluginTaskView));
                return response;
            },
            logger
        );

    public override Task<EnablePluginResponse> EnablePlugin(EnablePluginRequest request, ServerCallContext context) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    RequireOperationsWrite();
                    var id = ParsePluginId(request.Plugin);
                    plugins.SetEnabled(id, true);
                    broadcaster.Publish("host", PluginsChangedEvent, new { pluginId = id, enabled = true });
                    return new EnablePluginResponse
                    {
                        PluginId = id,
                        Enabled = true,
                        RestartRequired = true,
                    };
                },
                logger
            )
        );

    public override Task<DisablePluginResponse> DisablePlugin(
        DisablePluginRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    RequireOperationsWrite();
                    var id = ParsePluginId(request.Plugin);
                    plugins.SetEnabled(id, false);
                    broadcaster.Publish("host", PluginsChangedEvent, new { pluginId = id, enabled = false });
                    return new DisablePluginResponse
                    {
                        PluginId = id,
                        Enabled = false,
                        RestartRequired = true,
                    };
                },
                logger
            )
        );

    public override Task<ConfigurePluginSettingsResponse> ConfigurePluginSettings(
        ConfigurePluginSettingsRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    RequireOperationsWrite();
                    var id = ParsePluginId(request.Plugin);
                    using var document = ControlProtoMappers.ParseRequiredJsonObject(
                        request.SettingsJson,
                        "INVALID_PLUGIN_SETTINGS",
                        "Plugin settings must be a JSON object."
                    );
                    plugins.SetSettings(id, document.RootElement);
                    broadcaster.Publish("host", PluginsChangedEvent, new { pluginId = id });
                    return new ConfigurePluginSettingsResponse { PluginId = id, RestartRequired = true };
                },
                logger
            )
        );

    public override Task<InvokePluginHookResponse> InvokePluginHook(
        InvokePluginHookRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                RequireOperationsWrite();
                var id = ParsePluginId(request.Plugin);
                if (string.IsNullOrWhiteSpace(request.Hook))
                    throw RpcErrors.Create(
                        StatusCode.InvalidArgument,
                        "INVALID_HOOK",
                        "A lifecycle hook name is required."
                    );
                await plugins.InvokeHookAsync(id, request.Hook, services, context.CancellationToken);
                broadcaster.Publish("host", PluginsChangedEvent, new { pluginId = id, hook = request.Hook });
                return new InvokePluginHookResponse
                {
                    PluginId = id,
                    Hook = request.Hook,
                    Completed = true,
                };
            },
            logger
        );

    public override Task<InspectDaoResponse> InspectDao(InspectDaoRequest request, ServerCallContext context) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    RequireOperationsWrite();
                    var response = new InspectDaoResponse { CleanupNotice = RetentionRuntime.CleanupNotice };
                    response.Migrations.AddRange(
                        plugins.Migrator.InspectTracks().Select(ControlProtoMappers.ToSchemaMigrationTrackInfo)
                    );
                    response.Retention.AddRange(
                        plugins.Retention.List().Select(ControlProtoMappers.ToRetentionTargetView)
                    );
                    return response;
                },
                logger
            )
        );

    public override Task<CleanDaoRetentionResponse> CleanDaoRetention(
        CleanDaoRetentionRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    RequireOperationsWrite();
                    var retention = plugins.Retention.Clean(DateTimeOffset.UtcNow, context.CancellationToken);
                    broadcaster.Publish("host", "dao.changed", new { action = "clean" });
                    var response = new CleanDaoRetentionResponse();
                    response.Retention.AddRange(retention.Select(ControlProtoMappers.ToRetentionTargetView));
                    return response;
                },
                logger
            )
        );

    public override Task<PauseDaoRetentionResponse> PauseDaoRetention(
        PauseDaoRetentionRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var response = new PauseDaoRetentionResponse();
                    response.Retention.AddRange(ToggleRetention(request.Owner, request.Collection, enabled: false));
                    return response;
                },
                logger
            )
        );

    public override Task<ResumeDaoRetentionResponse> ResumeDaoRetention(
        ResumeDaoRetentionRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var response = new ResumeDaoRetentionResponse();
                    response.Retention.AddRange(ToggleRetention(request.Owner, request.Collection, enabled: true));
                    return response;
                },
                logger
            )
        );

    private IEnumerable<RetentionTargetView> ToggleRetention(string owner, string collection, bool enabled)
    {
        RequireOperationsWrite();
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(collection))
            throw RpcErrors.Create(
                StatusCode.InvalidArgument,
                "INVALID_RETENTION_TARGET",
                "Both owner and collection are required."
            );
        plugins.Retention.SetEnabled(owner, collection, enabled);
        broadcaster.Publish("host", "dao.changed", new { action = enabled ? "resume" : "pause" });
        return plugins.Retention.List().Select(ControlProtoMappers.ToRetentionTargetView);
    }

    private static string ParseWorkflowName(string name) =>
        ApiErrors.ParseResourceId(name, "workflows", "INVALID_WORKFLOW_NAME");

    private static string ParsePluginId(string name) =>
        ApiErrors.ParseResourceId(name, "plugins", "INVALID_PLUGIN_NAME");

    private static Dictionary<PipelinePort, IReadOnlyList<DataPacket>>? ParseBoundaryInputs(
        PipelinePlan plan,
        RepeatedField<WorkflowBoundaryInput> inputs
    )
    {
        if (inputs.Count == 0)
            return null;
        var declared = plan.Inputs.ToHashSet();
        var nodesById = plan.Nodes.ToDictionary(node => node.Definition.Id, StringComparer.Ordinal);
        var batches = new Dictionary<PipelinePort, List<DataPacket>>();
        foreach (var entry in inputs)
        {
            var portKey = new PipelinePort(entry.Node, entry.Port);
            if (!declared.Contains(portKey))
                throw new ArgumentException(
                    $"Unknown boundary input port '{entry.Node}.{entry.Port}'.",
                    nameof(inputs)
                );
            var descriptor = nodesById[entry.Node]
                .Descriptor.Inputs.Single(port => string.Equals(port.Name, entry.Port, StringComparison.Ordinal));
            if (!batches.TryGetValue(portKey, out var packets))
                batches[portKey] = packets = [];
            foreach (var rawJson in entry.PayloadsJson)
            {
                var payload = JsonSerializer.Deserialize(rawJson, descriptor.DataType, WorkflowJson.Options)
                    ?? throw new ArgumentException(
                        $"Boundary input '{entry.Node}.{entry.Port}' payload cannot be null.",
                        nameof(inputs)
                    );
                packets.Add(PacketCodec.CreatePacket(descriptor.DataType, payload));
            }
        }
        return batches.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<DataPacket>)pair.Value);
    }
}
