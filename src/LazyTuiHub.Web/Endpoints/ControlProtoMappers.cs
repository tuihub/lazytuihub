using System.Text.Json;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Control.V1;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using LazyTuiHub.Web.Access;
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
        if (description.Definition.Inputs is not null)
            definition.Inputs.AddRange(description.Definition.Inputs.Select(ToWorkflowBoundaryPort));
        if (description.Definition.Outputs is not null)
            definition.Outputs.AddRange(description.Definition.Outputs.Select(ToWorkflowBoundaryPort));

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
            Space = reference.Space,
        };

    public static WorkflowOutput ToWorkflowOutput(DataPacket packet) =>
        new()
        {
            Reference = packet.Reference is { } reference ? ToDataReference(reference) : null,
            PayloadJson = JsonSerializer.Serialize(packet.Payload, JsonOptions),
        };

    public static WorkflowExecutionTrace ToWorkflowExecutionTrace(WorkflowExecutionTraceRecord trace)
    {
        var proto = new WorkflowExecutionTrace
        {
            Workflow = trace.Description.Definition.Name,
            Overview = ToWorkflowOverview(trace.Description),
        };
        proto.Outputs.AddRange(trace.Outputs.Select(ToWorkflowOutput));
        proto.Progress.AddRange(trace.Progress.Select(ToNodeProgress));
        return proto;
    }

    public static WorkspaceSearchHit ToWorkspaceSearchHit(string pluginId, PluginSearchHit hit, string targetPath) =>
        new()
        {
            PluginId = pluginId,
            Category = hit.Category,
            Title = hit.Title,
            Subtitle = hit.Subtitle ?? string.Empty,
            TargetPath = targetPath,
            ResourceUri = hit.ResourceUri,
        };

    public static ClientAuthDescriptorInfo ToAuthDescriptorInfo(ClientAuthDescriptor descriptor) =>
        new()
        {
            Mode = descriptor.Mode,
            ProviderId = descriptor.ProviderId,
            DisplayName = descriptor.DisplayName,
            LoginUri = descriptor.LoginUri,
        };

    public static SpaceInfo ToSpaceInfo(AccessibleSpace space) =>
        new()
        {
            SpaceId = space.SpaceId,
            DisplayName = space.DisplayName,
            DefaultSpace = space.IsDefault,
            CanManage = space.CanManage,
            Shared = space.IsShared,
        };

    public static WebResourceLinkSummary ToWebResourceLinkSummary(
        string viewerPluginId,
        DeclaredResourceLinkSummary link
    ) =>
        new()
        {
            ViewerPluginId = viewerPluginId,
            Scope = link.Scope == ResourceNodeScope.Global ? "global" : "space",
            PathPattern = link.PathPattern,
            PageId = link.PageId,
            SubPathTemplate = link.SubPathTemplate,
        };

    public static AuthorizationFlowInfo ToAuthorizationFlowInfo(AuthorizationFlowRecord flow) =>
        new()
        {
            FlowId = flow.Id,
            Status = AccessFormat.FormatFlowStatus(flow.Status),
            ResourceUri = flow.ResourceUri,
            Mode = AccessFormat.FormatMode(flow.Mode),
            Denied = flow.IsDeny,
            RequesterPrincipalId = flow.RequesterPrincipalId,
            RequesterDisplayName = flow.RequesterDisplayName,
            TargetSubject = flow.TargetSubject,
            SubjectKind = flow.SubjectKind,
            Reason = flow.Reason ?? string.Empty,
            ResolutionNote = flow.ResolutionNote ?? string.Empty,
            ExternalUri = flow.ExternalUrl ?? string.Empty,
            CreateTime = ProtoTimestamp.FromDateTimeOffset(flow.CreatedAt),
            UpdateTime = ProtoTimestamp.FromDateTimeOffset(flow.UpdatedAt),
            ResolveTime = flow.ResolvedAt is { } resolved ? ProtoTimestamp.FromDateTimeOffset(resolved) : null,
            Resolver = flow.ResolvedBy ?? string.Empty,
        };

    public static InspectResourceResponse ToInspectResourceResponse(ResourceDebugInspection inspection)
    {
        var matchedNode = inspection.MatchedNode is { } node
            ? new ReflectedResourceNodeSummary
            {
                TemplatePath = node.TemplatePath,
                Scope = FormatScope(node.Scope),
                OwnerPluginId = node.OwnerPluginId ?? string.Empty,
                SourceType = node.SourceType,
                Member = node.MemberName,
            }
            : null;
        var response = new InspectResourceResponse
        {
            CanonicalUri = inspection.CanonicalUri,
            Authority = inspection.Authority,
            Scope = FormatScope(inspection.Scope),
            OwnerPluginId = inspection.OwnerPluginId ?? string.Empty,
            MatchedNode = matchedNode,
            EffectiveMode = AccessFormat.FormatMode(inspection.EffectiveMode),
            ResolvedViewPath = inspection.ResolvedViewPath ?? string.Empty,
        };
        response.PathSegments.AddRange(inspection.PathSegments);
        response.RemainingSegments.AddRange(inspection.RemainingSegments);
        response.CoveringGrants.AddRange(
            inspection.CoveringGrants.Select(grant => new ResourceDebugGrantInfo
            {
                Uri = grant.Uri,
                AllowMode = AccessFormat.FormatMode(grant.Allow),
                DenyMode = AccessFormat.FormatMode(grant.Deny),
            })
        );
        response.RelatedCapabilityGroups.AddRange(inspection.RelatedCapabilityGroups);
        return response;
    }

    private static string FormatScope(ResourceNodeScope scope) =>
        scope == ResourceNodeScope.Global ? "global" : "space";

    public static ManagedApiKeyInfo ToManagedApiKeyInfo(ManagedApiKeyRecord key) =>
        new()
        {
            KeyId = key.KeyId,
            DisplayName = key.DisplayName,
            Principal = key.PrincipalName,
            MaxMode = key.MaxMode,
            ScopedSpace = key.ScopedSpace,
            ExpireTime = key.ExpiresAt is { } expires ? ProtoTimestamp.FromDateTimeOffset(expires) : null,
            CreateTime = ProtoTimestamp.FromDateTimeOffset(key.CreatedAt),
        };

    public static InspectAccessResponse ToInspectAccessResponse(AccessManagementSnapshot snapshot)
    {
        var response = new InspectAccessResponse
        {
            AccessEnabled = snapshot.AccessEnabled,
            CanManageUsers = snapshot.CanManageUsers,
            CanManageDevices = snapshot.CanManageDevices,
            CanManageSpaceGrants = snapshot.CanManageSpaceGrants,
            PermissionProviderId = snapshot.PermissionProviderId,
            SupportsDirectGrants = snapshot.SupportsDirectGrants,
            SupportsPasswordUsers = snapshot.SupportsPasswordUsers,
            SupportsApiKeys = snapshot.SupportsApiKeys,
        };
        response.OwnedDevices.AddRange(snapshot.OwnedDevices);
        response.Users.AddRange(snapshot.Users.Select(ToManagedUserInfo));
        response.Devices.AddRange(snapshot.Devices.Select(ToManagedDeviceInfo));
        response.IssuedGrants.AddRange(
            snapshot.IssuedGrants.Select(grant => new IssuedGrantInfo
            {
                Username = grant.Username,
                Uri = grant.Uri,
                CanRead = grant.CanRead,
                CanWrite = grant.CanWrite,
                CanManage = grant.CanManage,
                Denied = grant.IsDeny,
                SubjectKind = grant.SubjectKind,
            })
        );
        if (snapshot.Spaces is not null)
            response.Spaces.AddRange(snapshot.Spaces.Select(ToSpaceInfo));
        if (snapshot.ApiKeys is not null)
            response.ApiKeys.AddRange(snapshot.ApiKeys.Select(ToManagedApiKeyInfo));
        return response;
    }

    public static ManagedUserInfo ToManagedUserInfo(ManagedUserRecord user) =>
        new()
        {
            UserId = user.UserId,
            Username = user.Username,
            DefaultSpace = user.DefaultSpace,
        };

    public static ManagedDeviceInfo ToManagedDeviceInfo(ManagedDeviceRecord device) =>
        new()
        {
            Device = device.Device,
            OwnerUsername = device.OwnerUsername,
            OwnerSpace = device.OwnerSpace,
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
        var protoDeclaration = new ProtoPluginDeclaration();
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

    private static WorkflowBoundaryPort ToWorkflowBoundaryPort(PipelinePort port) =>
        new() { Node = port.Node, Port = port.Port };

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
        protoPlan.Inputs.AddRange(plan.Inputs.Select(ToWorkflowBoundaryPort));
        protoPlan.Outputs.AddRange(plan.Outputs.Select(ToWorkflowBoundaryPort));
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
