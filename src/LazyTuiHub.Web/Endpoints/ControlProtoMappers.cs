using System.Text.Json;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Control.V1;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using ProtoPluginDeclaration = LazyTuiHub.Api.Control.V1.PluginDeclaration;
using ProtoPluginDependency = LazyTuiHub.Api.Control.V1.PluginDependency;
using ProtoPluginEntryPoints = LazyTuiHub.Api.Control.V1.PluginEntryPoints;
using ProtoPluginSpec = LazyTuiHub.Api.Control.V1.PluginSpec;
using ProtoPluginTaskView = LazyTuiHub.Api.Control.V1.PluginTaskView;
using ProtoTimestamp = Google.Protobuf.WellKnownTypes.Timestamp;
using ProtoWorkflowProblem = LazyTuiHub.Api.Control.V1.WorkflowProblem;

namespace LazyTuiHub.Web.Endpoints;

internal static class ControlProtoMappers
{
    private const int DefaultBufferCapacity = 16;

    public static JsonSerializerOptions JsonOptions { get; } =
        new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    public static JsonDocument ParseRequiredJsonObject(string json, string reason, string message)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw RpcErrors.Create(StatusCode.InvalidArgument, reason, message);
        var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind == JsonValueKind.Object)
            return document;
        document.Dispose();
        throw RpcErrors.Create(StatusCode.InvalidArgument, reason, message);
    }

    public static PipelineDefinition ToPipelineDefinition(WorkflowDefinition? definition)
    {
        if (definition is null || string.IsNullOrWhiteSpace(definition.Workflow))
            throw RpcErrors.Create(
                StatusCode.InvalidArgument,
                "INVALID_WORKFLOW",
                "A workflow definition with a non-empty workflow name is required."
            );
        if (definition.BufferCapacity < 0)
            throw RpcErrors.Create(
                StatusCode.InvalidArgument,
                "INVALID_BUFFER_CAPACITY",
                "Buffer capacity must be positive."
            );

        var nodes = new PipelineNode[definition.Nodes.Count];
        for (var i = 0; i < definition.Nodes.Count; i++)
        {
            var node = definition.Nodes[i];
            JsonElement settings;
            if (string.IsNullOrWhiteSpace(node.SettingsJson))
            {
                using var empty = JsonDocument.Parse("{}");
                settings = empty.RootElement.Clone();
            }
            else
            {
                using var parsed = ParseRequiredJsonObject(
                    node.SettingsJson,
                    "INVALID_NODE_SETTINGS",
                    "Node settings must be a JSON object."
                );
                settings = parsed.RootElement.Clone();
            }

            nodes[i] = new PipelineNode(
                node.Id,
                node.Type,
                settings,
                string.IsNullOrWhiteSpace(node.PluginId) ? null : node.PluginId,
                node.RequiredResources.Count > 0 ? node.RequiredResources.ToArray() : null
            );
        }

        var edges = definition
            .Connections.Select(edge => new PipelineEdge(edge.Source, edge.SourcePort, edge.Target, edge.TargetPort))
            .ToArray();

        return new PipelineDefinition(
            definition.Workflow,
            nodes,
            edges,
            definition.BufferCapacity == 0 ? DefaultBufferCapacity : definition.BufferCapacity
        );
    }

    public static WorkflowNodeDescriptor ToNodeDescriptor(NodeDescriptor descriptor, string? ownerPlugin)
    {
        var result = new WorkflowNodeDescriptor
        {
            Type = descriptor.Type,
            Module = descriptor.Module,
            OwnerPlugin = ownerPlugin ?? string.Empty,
            RequiredResource = descriptor.RequiredResource ?? string.Empty,
        };
        result.Inputs.AddRange(descriptor.Inputs.Select(ToPortDescriptor));
        result.Outputs.AddRange(descriptor.Outputs.Select(ToPortDescriptor));
        return result;
    }

    public static WorkflowOverview ToWorkflowOverview(WorkflowDescription description)
    {
        var definition = new WorkflowDefinition
        {
            Workflow = description.Definition.Name,
            BufferCapacity = description.Definition.BufferCapacity,
        };
        foreach (var node in description.Definition.Nodes)
        {
            var protoNode = new WorkflowNode
            {
                Id = node.Id,
                Type = node.Type,
                PluginId = node.PluginId ?? string.Empty,
                SettingsJson = node.Settings.ValueKind == JsonValueKind.Undefined ? "{}" : node.Settings.GetRawText(),
            };
            if (node.Requires is not null)
                protoNode.RequiredResources.AddRange(node.Requires);
            definition.Nodes.Add(protoNode);
        }
        definition.Connections.AddRange(description.Definition.Edges.Select(ToWorkflowConnection));

        var overview = new WorkflowOverview
        {
            Workflow = description.Definition.Name,
            Definition = definition,
            Executable = description.Executable,
            Plan = description.Plan is { } plan ? ToWorkflowPlan(plan) : null,
        };
        overview.Problems.AddRange(
            description.Problems.Select(problem => new ProtoWorkflowProblem
            {
                NodeId = problem.NodeId ?? string.Empty,
                NodeType = problem.NodeType ?? string.Empty,
                PluginId = problem.PluginId ?? string.Empty,
                Reason = problem.Reason,
            })
        );
        return overview;
    }

    public static WorkflowDataReference ToDataReference(DataReference reference) =>
        new()
        {
            Type = reference.Type,
            Key = reference.Key,
            Account = reference.Account,
        };

    public static WorkflowNodeProgress ToNodeProgress(NodeProgress item)
    {
        var progress = new WorkflowNodeProgress
        {
            NodeId = item.NodeId,
            State = item.State,
            MessageKey = item.MessageKey ?? string.Empty,
            Instance = item.Instance ?? string.Empty,
            Reference = item.Reference is { } reference ? ToDataReference(reference) : null,
            Detail = item.Detail ?? string.Empty,
        };
        if (item.MissingPorts is not null)
            progress.MissingPorts.AddRange(item.MissingPorts);
        return progress;
    }

    public static PluginRecordView ToPluginRecordView(PluginView view)
    {
        var spec = view.Saved.Spec;
        var protoSpec = new ProtoPluginSpec
        {
            Id = spec.Id,
            DisplayName = spec.Name,
            Assembly = spec.Assembly,
            EntryPoints = new ProtoPluginEntryPoints
            {
                Server = spec.EntryPoints.Server ?? string.Empty,
                Client = spec.EntryPoints.Client ?? string.Empty,
            },
            Required = spec.Required,
            Version = spec.Version ?? string.Empty,
            WebEntry = spec.WebEntry ?? string.Empty,
        };
        if (spec.Requires is not null)
            protoSpec.Dependencies.AddRange(spec.Requires.Select(ToPluginDependency));
        if (spec.CompatibleWith is not null)
            protoSpec.CompatiblePlugins.AddRange(spec.CompatibleWith.Select(ToPluginDependency));

        var declaration = view.Saved.Declaration;
        var protoDeclaration = new ProtoPluginDeclaration
        {
            HasCleanup = declaration.HasCleanup,
            HasUninstall = declaration.HasUninstall,
        };
        protoDeclaration.Nodes.AddRange(declaration.Nodes.Select(ToDeclaredNodeSummary));
        protoDeclaration.DataTypes.AddRange(declaration.DataTypes);
        protoDeclaration.Commands.AddRange(declaration.Commands);
        protoDeclaration.Tasks.AddRange(
            declaration.Tasks.Select(task =>
            {
                var summary = new DeclaredTaskSummary { Id = task.Id };
                summary.Workflows.AddRange(task.Workflows);
                return summary;
            })
        );
        protoDeclaration.DaoOffers.AddRange(declaration.DaoOffers.Select(ToDaoCapability));
        protoDeclaration.DaoRequirements.AddRange(declaration.DaoRequirements.Select(ToDaoRequirement));
        protoDeclaration.Pages.AddRange(
            declaration.Pages.Select(page =>
            {
                var summary = new DeclaredPageSummary
                {
                    Id = page.Id,
                    Title = page.Title,
                    Icon = page.Icon ?? string.Empty,
                    Order = page.Order,
                };
                if (page.LocalizedTitles is not null)
                {
                    foreach (var entry in page.LocalizedTitles)
                        summary.LocalizedTitles[entry.Key] = entry.Value;
                }
                return summary;
            })
        );

        return new PluginRecordView
        {
            Saved = new SavedPluginRecord
            {
                Spec = protoSpec,
                Enabled = view.Saved.Enabled,
                SettingsJson =
                    view.Saved.Settings.ValueKind == JsonValueKind.Undefined ? "{}" : view.Saved.Settings.GetRawText(),
                Declaration = protoDeclaration,
            },
            Availability = view.Availability,
            Activation = view.Activation,
            Reason = view.Reason ?? string.Empty,
        };
    }

    public static ProtoPluginTaskView ToPluginTaskView(LazyTuiHub.Plugins.PluginTaskView task)
    {
        var result = new ProtoPluginTaskView
        {
            PluginId = task.PluginId,
            TaskId = task.Declaration.Id,
            State = task.State,
            Detail = task.Reason ?? string.Empty,
        };
        result.Workflows.AddRange(task.Declaration.Workflows);
        return result;
    }

    public static DaoCapabilityInfo ToDaoCapability(DaoCapability capability) =>
        new()
        {
            Mode = capability.Mode.ToString(),
            Contract = capability.Contract,
            Instance = capability.Instance,
            Backend = capability.Backend,
        };

    public static DaoRequirementInfo ToDaoRequirement(DaoRequirement requirement) =>
        new()
        {
            Key = requirement.Name,
            Mode = requirement.Mode.ToString(),
            Contract = requirement.Contract,
            Instance = requirement.Instance,
            Backend = requirement.Backend ?? string.Empty,
        };

    public static DaoPluginRequirementInfo ToDaoPluginRequirementInfo(PluginView plugin)
    {
        var info = new DaoPluginRequirementInfo
        {
            Plugin = plugin.Saved.Spec.Id,
            Activation = plugin.Activation,
            Reason = plugin.Reason ?? string.Empty,
        };
        info.DaoRequirements.AddRange(plugin.Saved.Declaration.DaoRequirements.Select(ToDaoRequirement));
        info.DaoOffers.AddRange(plugin.Saved.Declaration.DaoOffers.Select(ToDaoCapability));
        return info;
    }

    public static RetentionTargetView ToRetentionTargetView(RetentionView view) =>
        new()
        {
            Saved = new RetentionRecordInfo
            {
                Owner = view.Saved.Owner,
                Requirement = ToDaoRequirement(view.Saved.Requirement),
                Table = new DaoTableInfo { TableNamespace = view.Saved.Table.Namespace, Table = view.Saved.Table.Name },
                Enabled = view.Saved.Enabled,
                LastCleanTime = view.Saved.LastCleaned is { } cleaned
                    ? ProtoTimestamp.FromDateTimeOffset(cleaned)
                    : null,
                LastDeletedCount = view.Saved.LastDeleted,
                LastError = view.Saved.LastError ?? string.Empty,
            },
            State = view.State,
            Reason = view.Reason ?? string.Empty,
        };

    public static CapabilityActionInfo ToCapabilityAction(Capability capability)
    {
        var info = new CapabilityActionInfo
        {
            Action = capability.Name,
            Description = capability.Description ?? string.Empty,
            DataLossNotice = capability.DataLossNotice ?? string.Empty,
        };
        info.Parameters.AddRange(capability.Parameters.Where(parameter => parameter.IsInput).Select(ToCapabilityParam));
        return info;
    }

    private static WorkflowPortDescriptor ToPortDescriptor(PortDescriptor port) =>
        new()
        {
            Port = port.Name,
            DataType = port.DataType.FullName ?? port.DataType.Name,
            Delivery = port.Delivery.ToString(),
        };

    private static WorkflowPortDescriptor ToDeclaredPort(DeclaredPort port) =>
        new()
        {
            Port = port.Name,
            DataType = port.DataType,
            Delivery = port.Delivery,
        };

    private static WorkflowConnection ToWorkflowConnection(PipelineEdge edge) =>
        new()
        {
            Source = edge.Source,
            SourcePort = edge.SourcePort,
            Target = edge.Target,
            TargetPort = edge.TargetPort,
        };

    private static WorkflowPlan ToWorkflowPlan(PipelinePlan plan)
    {
        var protoPlan = new WorkflowPlan { BufferCapacity = plan.BufferCapacity };
        foreach (var node in plan.Nodes)
        {
            var planned = new PlannedWorkflowNode
            {
                Id = node.Definition.Id,
                Type = node.Definition.Type,
                PluginId = node.Definition.PluginId ?? string.Empty,
                Instance = node.Instance,
                ExecutionMode = node.ExecutionMode.ToString(),
            };
            planned.Candidates.AddRange(node.Candidates);
            planned.Requirements.AddRange(node.Requirements);
            protoPlan.Nodes.Add(planned);
        }
        protoPlan.Connections.AddRange(plan.Connections.Select(ToWorkflowConnection));
        foreach (var (endpoint, error) in plan.Inventory.Unavailable)
            protoPlan.UnavailablePeers[endpoint] = error;
        return protoPlan;
    }

    private static ProtoPluginDependency ToPluginDependency(LazyTuiHub.Plugins.PluginDependency dependency) =>
        new() { Id = dependency.Id, Version = dependency.Version ?? string.Empty };

    private static DeclaredNodeSummary ToDeclaredNodeSummary(DeclaredNode node)
    {
        var summary = new DeclaredNodeSummary
        {
            Type = node.Type,
            Module = node.Module,
            RequiredResource = node.RequiredResource ?? string.Empty,
        };
        summary.Inputs.AddRange(node.Inputs.Select(ToDeclaredPort));
        summary.Outputs.AddRange(node.Outputs.Select(ToDeclaredPort));
        return summary;
    }

    private static CapabilityParameterInfo ToCapabilityParam(CapabilityParameter parameter)
    {
        var underlying = Nullable.GetUnderlyingType(parameter.ValueType) ?? parameter.ValueType;
        var defaultValue = parameter.DefaultValue is Enum enumValue ? enumValue.ToString() : parameter.DefaultValue;
        var info = new CapabilityParameterInfo
        {
            Parameter = parameter.Name,
            Kind = ClassifyParameter(parameter, underlying),
            Optional = parameter.Optional,
            DefaultValueJson = defaultValue is null
                ? string.Empty
                : JsonSerializer.Serialize(defaultValue, JsonOptions),
            ValueType = underlying.Name,
        };
        if (underlying.IsEnum)
            info.Choices.AddRange(Enum.GetNames(underlying));
        return info;
    }

    private static string ClassifyParameter(CapabilityParameter parameter, Type underlying)
    {
        if (parameter.IsSecret)
            return "secret";
        if (underlying == typeof(bool))
            return "boolean";
        if (underlying.IsEnum)
            return "enum";
        if (IsNumericType(underlying))
            return "number";
        return "text";
    }

    private static bool IsNumericType(Type type) =>
        type == typeof(byte)
        || type == typeof(sbyte)
        || type == typeof(short)
        || type == typeof(ushort)
        || type == typeof(int)
        || type == typeof(uint)
        || type == typeof(long)
        || type == typeof(ulong)
        || type == typeof(float)
        || type == typeof(double)
        || type == typeof(decimal);
}
