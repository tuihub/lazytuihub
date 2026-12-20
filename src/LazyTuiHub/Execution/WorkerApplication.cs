using System.Text.Json;
using Google.Protobuf;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Execution.V1;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Execution;

internal sealed partial class WorkerApplication : IWorkerApi
{
    private readonly WorkflowRuntime workflows;
    private readonly ILogger<WorkerApplication> logger;
    private readonly string instance;
    private readonly HashSet<string> exports;
    private readonly HashSet<string> resources;

    public WorkerApplication(IConfiguration configuration, WorkflowRuntime workflows, ILogger<WorkerApplication> logger)
    {
        this.workflows = workflows;
        this.logger = logger;
        var section = configuration.GetSection("Cluster");
        instance = ClusterConfiguration.Required(section, "Id");
        exports = ClusterConfiguration.Set(section, "Export");
        resources = ClusterConfiguration.Set(section, "Resources");
        resources.Add(ExecutionTopology.InstanceResource(instance));
    }

    public Task<DescribeWorkerResponse> DescribeWorkerAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(
            new DescribeWorkerResponse
            {
                Instance = instance,
                Resources = { resources },
                RepeatableOperations =
                {
                    workflows.Registry.PacketOperations(PacketExecutionMode.Repeatable).Where(exports.Contains),
                },
                OwnedOperations =
                {
                    workflows.Registry.PacketOperations(PacketExecutionMode.Owned).Where(exports.Contains),
                },
            }
        );
    }

    public async Task<ExecutePacketResponse> ExecutePacketAsync(
        ExecutePacketRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (!string.Equals(request.Instance, instance, StringComparison.Ordinal))
            throw RpcErrors.Create(
                StatusCode.FailedPrecondition,
                "INSTANCE_MISMATCH",
                "The requested execution instance does not match this worker."
            );
        if (!exports.Contains(request.NodeType))
            throw RpcErrors.Create(
                StatusCode.PermissionDenied,
                "NOT_EXPORTED",
                "This worker does not export the requested operation."
            );
        if (!request.RequiredResources.All(resources.Contains))
            throw RpcErrors.Create(
                StatusCode.Unavailable,
                "RESOURCE_UNAVAILABLE",
                "This instance no longer offers the required resources."
            );
        try
        {
            var settings = JsonSerializer.Deserialize<JsonElement>(request.Settings.Span);
            if (settings.ValueKind != JsonValueKind.Object)
                throw new JsonException("Node settings must be an object.");
            var inputs = request.Inputs.Select(item => new WirePacket(item.Port, item.Packet.ToByteArray())).ToArray();
            var outputs = await workflows.Registry.InvokePacketAsync(
                request.NodeType,
                request.Repeatable ? PacketExecutionMode.Repeatable : PacketExecutionMode.Owned,
                resources,
                inputs,
                settings,
                cancellationToken
            );
            LogCompletion(logger, instance, request.NodeType);
            var response = new ExecutePacketResponse();
            response.Outputs.AddRange(
                outputs.Select(item => new WirePortPacket
                {
                    Port = item.Port,
                    Packet = ByteString.CopyFrom(item.Packet),
                })
            );
            return response;
        }
        catch (InstanceUnavailableException error)
        {
            throw RpcErrors.Create(StatusCode.Unavailable, "INSTANCE_UNAVAILABLE", error.Message);
        }
        catch (JsonException)
        {
            throw RpcErrors.Create(
                StatusCode.InvalidArgument,
                "INVALID_PACKET",
                "The packet or settings do not match this operation."
            );
        }
        catch (PacketRejectedException error)
        {
            throw RpcErrors.Create(StatusCode.FailedPrecondition, "UPSTREAM_REJECTED", error.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Instance {Instance} executed {Operation}.")]
    private static partial void LogCompletion(ILogger logger, string instance, string operation);
}
