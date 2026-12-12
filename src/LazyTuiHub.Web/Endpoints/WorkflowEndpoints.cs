using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web.Endpoints;

internal static class WorkflowEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/web/workflows", ListAsync);
        app.MapGet("/api/web/workflows/{name}", GetAsync);
        app.MapPut("/api/web/workflows/{name}", SaveAsync);
        app.MapPost("/api/web/workflows/{name}/execute", ExecuteAsync);
    }

    private static Task<IResult> ListAsync(ResourceAccess access, WorkflowRuntime workflows, CancellationToken token) =>
        WebApiHelpers.RunAsync(async () =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            var nodes = workflows
                .Registry.Descriptors.OrderBy(descriptor => descriptor.Type, StringComparer.Ordinal)
                .Select(descriptor => new
                {
                    type = descriptor.Type,
                    module = descriptor.Module,
                    ownerPlugin = workflows.OwnerOf(descriptor.Type),
                    requiredResource = descriptor.RequiredResource,
                    inputs = descriptor.Inputs.Select(FormatPort).ToArray(),
                    outputs = descriptor.Outputs.Select(FormatPort).ToArray(),
                })
                .ToArray();

            var descriptions = await Task.WhenAll(
                workflows.List().Select(definition => workflows.DescribeAsync(definition, token))
            );
            return WebApiHelpers.Json(new { nodes, workflows = descriptions.Select(FormatDescription).ToArray() });
        });

    private static Task<IResult> GetAsync(
        string name,
        ResourceAccess access,
        WorkflowRuntime workflows,
        CancellationToken token
    ) =>
        WebApiHelpers.RunAsync(async () =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            var description = await workflows.DescribeAsync(workflows.Get(name), token);
            return WebApiHelpers.Json(FormatDescription(description));
        });

    private static Task<IResult> SaveAsync(
        string name,
        HttpRequest request,
        ResourceAccess access,
        WorkflowRuntime workflows,
        IWebEventBroadcaster broadcaster,
        CancellationToken token
    ) =>
        WebApiHelpers.RunAsync(async () =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            var incoming = await WebApiHelpers.ReadBodyAsync<PipelineDefinition>(request, token);
            if (
                !string.IsNullOrWhiteSpace(incoming.Name)
                && !string.Equals(incoming.Name, name, StringComparison.Ordinal)
            )
                return WebApiHelpers.BadRequest($"Workflow name '{incoming.Name}' does not match route '{name}'.");
            var normalized = incoming with { Name = name };
            workflows.Save(normalized, replace: true);
            broadcaster.Publish("host", "workflows.changed", new { name });
            var description = await workflows.DescribeAsync(workflows.Get(name), token);
            return WebApiHelpers.Json(FormatDescription(description));
        });

    private static Task<IResult> ExecuteAsync(
        string name,
        ResourceAccess access,
        WorkflowRuntime workflows,
        IWebEventBroadcaster broadcaster,
        CancellationToken token
    ) =>
        WebApiHelpers.RunAsync(async () =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            var description = await workflows.DescribeAsync(workflows.Get(name), token);
            var plan = description.ExecutablePlan();
            var outputs = new List<object>();
            var progress = new List<NodeProgress>();
            await workflows.Runner.RunAsync(
                plan,
                new(
                    Output: (packet, ct) =>
                    {
                        ct.ThrowIfCancellationRequested();
                        outputs.Add(new { reference = packet.Reference, payload = packet.Payload });
                        return ValueTask.CompletedTask;
                    },
                    Continuous: false,
                    Progress: item => progress.Add(item)
                ),
                token
            );
            broadcaster.Publish("host", "workflows.executed", new { name, outputCount = outputs.Count });
            return WebApiHelpers.Json(
                new
                {
                    name,
                    outputs,
                    progress,
                }
            );
        });

    private static object FormatPort(PortDescriptor port) =>
        new
        {
            name = port.Name,
            dataType = port.DataType.FullName ?? port.DataType.Name,
            delivery = port.Delivery.ToString(),
        };

    private static object FormatDescription(WorkflowDescription description) =>
        new
        {
            name = description.Definition.Name,
            definition = description.Definition,
            executable = description.Executable,
            problems = description.Problems,
            plan = description.Plan is { } plan
                ? new
                {
                    bufferCapacity = plan.BufferCapacity,
                    nodes = plan.Nodes.Select(node => new
                    {
                        id = node.Definition.Id,
                        type = node.Definition.Type,
                        pluginId = node.Definition.PluginId,
                        instance = node.Instance,
                        candidates = node.Candidates,
                        executionMode = node.ExecutionMode.ToString(),
                        requirements = node.Requirements,
                    }),
                    connections = plan.Connections,
                    unavailablePeers = plan.Inventory.Unavailable,
                }
                : null,
        };
}
