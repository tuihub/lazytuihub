using System.Text.Json;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Control.V1;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using LazyTuiHub.Web.Access;
using LazyTuiHub.Web.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ProtoGrant = LazyTuiHub.Api.Control.V1.WorkspaceGrant;

namespace LazyTuiHub.Web.Endpoints;

internal sealed partial class ControlServiceEndpoint(
    IWebSessionInspector inspector,
    IAccountManagement accessManagement,
    ResourceAccess access,
    PluginRuntime plugins,
    WebAssetStore assets,
    ExecutionTopology topology,
    WorkflowRuntime workflows,
    IConfiguration configuration,
    IWebEventBroadcaster broadcaster,
    CapabilityCatalog catalog,
    IServiceProvider services,
    ILogger<ControlServiceEndpoint> logger
) : ControlService.ControlServiceBase
{
    private const int PeerProbeTimeoutSeconds = 3;
    private const string OperationsResource = "operations";

    public override Task<InspectWorkspaceStatusResponse> InspectWorkspaceStatus(
        InspectWorkspaceStatusRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            new InspectWorkspaceStatusResponse
            {
                AccessEnabled = inspector.AccessEnabled,
                ClusterId = topology.Instance,
            }
        );

    public override Task<BootstrapWorkspaceResponse> BootstrapWorkspace(
        BootstrapWorkspaceRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var identity = inspector.Inspect(context.GetHttpContext());
                    var canManageOperations = access.Allows(
                        ResourceUri.SystemControl(OperationsResource),
                        AccessMode.Write
                    );
                    var session = BuildSession(identity, canManageOperations);

                    var activeViews = plugins
                        .List()
                        .Where(view => plugins.IsActive(view.Saved.Spec.Id))
                        .OrderBy(view => view.Saved.Spec.Id, StringComparer.Ordinal)
                        .ToArray();

                    var response = new BootstrapWorkspaceResponse
                    {
                        AccessEnabled = inspector.AccessEnabled,
                        Session = session,
                        Cluster = new ClusterSummary { Id = topology.Instance, PeerCount = topology.Peers.Count },
                    };
                    response.Cluster.Resources.AddRange(topology.Resources.Order(StringComparer.Ordinal));
                    response.ActivePluginIds.AddRange(activeViews.Select(view => view.Saved.Spec.Id));
                    response.Pages.AddRange(BuildOrderedPages(activeViews));
                    return response;
                },
                logger
            )
        );

    public override Task<InspectClusterResponse> InspectCluster(
        InspectClusterRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                RequireOperationsWrite();
                var repeatable = workflows
                    .Registry.PacketOperations(PacketExecutionMode.Repeatable)
                    .Order(StringComparer.Ordinal)
                    .ToArray();
                var owned = workflows
                    .Registry.PacketOperations(PacketExecutionMode.Owned)
                    .Order(StringComparer.Ordinal)
                    .ToArray();
                var configuredExports = (configuration.GetSection("Cluster:Export").Get<string[]>() ?? [])
                    .Order(StringComparer.Ordinal)
                    .ToArray();

                var primary = new PrimaryNodeInfo { Id = topology.Instance };
                primary.Resources.AddRange(topology.Resources.Order(StringComparer.Ordinal));
                primary.RepeatableOperations.AddRange(repeatable);
                primary.OwnedOperations.AddRange(owned);
                primary.ExportedOperations.AddRange(
                    configuredExports.Length > 0
                        ? configuredExports
                        : repeatable.Concat(owned).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
                );

                var peerReports = await Task.WhenAll(
                    topology.Peers.Select(peer => ProbePeerAsync(peer, context.CancellationToken))
                );
                var response = new InspectClusterResponse { Primary = primary };
                response.Peers.AddRange(
                    peerReports
                        .OrderBy(peer => peer.Id, StringComparer.Ordinal)
                        .ThenBy(peer => peer.Endpoint, StringComparer.Ordinal)
                );
                return response;
            },
            logger
        );

    public override Task<InspectCapabilitiesResponse> InspectCapabilities(
        InspectCapabilitiesRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var response = new InspectCapabilitiesResponse();
                    foreach (var group in catalog.Groups)
                    {
                        var info = new CapabilityGroupInfo { Group = group.Name };
                        info.Actions.AddRange(group.Actions.Select(ControlProtoMappers.ToCapabilityAction));
                        response.Groups.Add(info);
                    }
                    return response;
                },
                logger
            )
        );

    public override Task<InvokeCapabilityResponse> InvokeCapability(
        InvokeCapabilityRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                if (string.IsNullOrWhiteSpace(request.Group) || string.IsNullOrWhiteSpace(request.Action))
                    throw RpcErrors.Create(
                        StatusCode.InvalidArgument,
                        "INVALID_CAPABILITY",
                        "Both group and action are required."
                    );
                var capability = catalog.Get(request.Group).Get(request.Action);
                var outputs = new List<object>();
                var notifications = new List<string>();
                var output = new InteractionOutput(outputs.Add, notifications.Add);

                string? ReadArgument(string name)
                {
                    if (!request.ArgumentsJson.TryGetValue(name, out var raw))
                        return null;
                    return DecodeCapabilityArgument(raw);
                }

                string ReadSecret(string name)
                {
                    if (request.Secrets.TryGetValue(name, out var value))
                        return value;
                    return ReadArgument(name) ?? string.Empty;
                }

                var captureTraces = access.Allows(ResourceUri.SystemControl(OperationsResource), AccessMode.Write);
                IReadOnlyList<WorkflowExecutionTraceRecord> capturedTraces = [];
                object? value;
                if (captureTraces)
                {
                    using var traceScope = workflows.CaptureTraces(out capturedTraces);
                    value = await capability.InvokeAsync(ReadArgument, ReadSecret, output, context.CancellationToken);
                }
                else
                {
                    value = await capability.InvokeAsync(ReadArgument, ReadSecret, output, context.CancellationToken);
                }
                var ok = value is not UnsuccessfulResult;
                var result = value is UnsuccessfulResult unsuccessful ? unsuccessful.Detail : value;
                broadcaster.Publish(
                    "host",
                    "capabilities.executed",
                    new
                    {
                        group = request.Group,
                        action = request.Action,
                        ok,
                    }
                );

                var response = new InvokeCapabilityResponse
                {
                    Ok = ok,
                    ResultJson = result is null
                        ? string.Empty
                        : JsonSerializer.Serialize(result, ControlProtoMappers.JsonOptions),
                };
                response.OutputsJson.AddRange(
                    outputs.Select(item => JsonSerializer.Serialize(item, ControlProtoMappers.JsonOptions))
                );
                response.Notifications.AddRange(notifications);
                response.WorkflowTraces.AddRange(capturedTraces.Select(ControlProtoMappers.ToWorkflowExecutionTrace));
                return response;
            },
            logger
        );

    public override Task<BrowseFilesystemResponse> BrowseFilesystem(
        BrowseFilesystemRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var permitted =
                        access.Allows(ResourceUri.SystemControl(OperationsResource), AccessMode.Write)
                        || plugins.AllowsFilesystemBrowse(access);
                    if (!permitted)
                        throw new AccessDeniedException();

                    var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    var homePath =
                        !string.IsNullOrWhiteSpace(home) && Directory.Exists(home) ? Path.GetFullPath(home) : null;

                    if (string.IsNullOrWhiteSpace(request.Path))
                    {
                        var rootResponse = new BrowseFilesystemResponse { Home = homePath ?? string.Empty };
                        rootResponse.Entries.AddRange(RootEntries(homePath));
                        return rootResponse;
                    }

                    var fullPath = Path.GetFullPath(request.Path);
                    if (!Directory.Exists(fullPath))
                        throw new KeyNotFoundException($"Directory not found: {fullPath}");

                    var response = new BrowseFilesystemResponse
                    {
                        Path = fullPath,
                        Parent = Directory.GetParent(fullPath)?.FullName ?? string.Empty,
                        Home = homePath ?? string.Empty,
                    };
                    response.Entries.AddRange(ReadSubdirectories(fullPath));
                    return response;
                },
                logger
            )
        );

    private void RequireOperationsWrite()
    {
        if (!access.Allows(ResourceUri.SystemControl(OperationsResource), AccessMode.Write))
            throw new AccessDeniedException();
    }

    private WorkspaceSession BuildSession(WorkspaceIdentity? identity, bool canManageOperations)
    {
        if (identity is null)
            return new WorkspaceSession
            {
                Username = "local",
                Account = access.Account,
                OwnsAccount = true,
                CanManageOperations = canManageOperations,
            };

        var session = new WorkspaceSession
        {
            Username = identity.Username,
            Account = identity.Account,
            ExpireTime = Timestamp.FromDateTimeOffset(identity.Expires),
            OwnsAccount = identity.OwnsAccount,
            CanManageOperations = canManageOperations,
        };
        session.Grants.AddRange(
            identity.Grants.Select(grant => new ProtoGrant
            {
                Uri = grant.Uri,
                CanRead = grant.CanRead,
                CanWrite = grant.CanWrite,
            })
        );
        return session;
    }

    private IEnumerable<WebPageSummary> BuildOrderedPages(PluginView[] activeViews)
    {
        var pagesByPlugin = plugins
            .ActivePages.Where(item => IsPagePermitted(access, item.Page))
            .GroupBy(item => item.Owner, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group =>
                    group
                        .Select(item => item.Page)
                        .OrderBy(page => page.Order)
                        .ThenBy(page => page.Title, StringComparer.Ordinal)
                        .ThenBy(page => page.Id, StringComparer.Ordinal)
                        .ToArray(),
                StringComparer.Ordinal
            );

        var flatPages = new List<WebPageSummary>();
        foreach (var view in activeViews)
        {
            var spec = view.Saved.Spec;
            var id = spec.Id;
            var declaredPages = pagesByPlugin.GetValueOrDefault(id);
            if (declaredPages is null or { Length: 0 })
                continue;
            var entryUri =
                spec.WebEntry is { Length: > 0 } entry && assets.HasPluginAsset(id, entry)
                    ? $"/plugins/{id}/assets/{entry}"
                    : string.Empty;
            var styleUri =
                entryUri.Length > 0 && assets.HasPluginAsset(id, "style.css")
                    ? $"/plugins/{id}/assets/style.css"
                    : string.Empty;
            foreach (var page in declaredPages)
            {
                var summary = new WebPageSummary
                {
                    PluginId = id,
                    Id = page.Id,
                    Title = page.Title,
                    Icon = page.Icon ?? string.Empty,
                    Order = page.Order,
                    EntryUri = entryUri,
                    StyleUri = styleUri,
                };
                if (page.LocalizedTitles is not null)
                {
                    foreach (var (locale, localizedTitle) in page.LocalizedTitles)
                        summary.LocalizedTitles[locale] = localizedTitle;
                }
                flatPages.Add(summary);
            }
        }

        return flatPages
            .OrderBy(page => page.Order)
            .ThenBy(page => page.Title, StringComparer.Ordinal)
            .ThenBy(page => page.PluginId, StringComparer.Ordinal)
            .ThenBy(page => page.Id, StringComparer.Ordinal);
    }

    private static bool IsPagePermitted(ResourceAccess access, DeclaredPage page)
    {
        if (page.RequiredReadResource is not { } required)
            return true;
        var uri = required.UriFor(access.Account);
        if (access.Allows(uri, required.Mode))
            return true;
        if (required.Mode != AccessMode.Read)
            return false;
        var children = access.ReadableChildren(uri);
        return children is null || children.Length > 0;
    }

    private static async Task<PeerNodeStatus> ProbePeerAsync(IExecutionPeer peer, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(PeerProbeTimeoutSeconds));
        try
        {
            var inventory = await peer.InspectAsync(timeout.Token);
            var repeatable = inventory.RepeatableOperations.Order(StringComparer.Ordinal).ToArray();
            var owned = inventory.OwnedOperations.Order(StringComparer.Ordinal).ToArray();
            var status = new PeerNodeStatus
            {
                Endpoint = peer.Endpoint,
                Id = inventory.Instance,
                Online = true,
            };
            status.Resources.AddRange(inventory.Resources.Order(StringComparer.Ordinal));
            status.RepeatableOperations.AddRange(repeatable);
            status.OwnedOperations.AddRange(owned);
            status.ExportedOperations.AddRange(
                repeatable.Concat(owned).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            );
            return status;
        }
        catch (InstanceUnavailableException error)
        {
            return new PeerNodeStatus { Endpoint = peer.Endpoint, Error = error.Message };
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return new PeerNodeStatus { Endpoint = peer.Endpoint, Error = "Peer probe timed out." };
        }
    }

    private static string? DecodeCapabilityArgument(string raw)
    {
        try
        {
            using var document = JsonDocument.Parse(raw);
            return document.RootElement.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                JsonValueKind.String => document.RootElement.GetString(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => document.RootElement.GetRawText(),
            };
        }
        catch (JsonException)
        {
            return raw;
        }
    }

    private static IEnumerable<FilesystemEntry> RootEntries(string? homePath)
    {
        if (OperatingSystem.IsWindows())
            return DriveInfo
                .GetDrives()
                .Where(IsReadyDrive)
                .Select(drive => new FilesystemEntry { DisplayName = drive.Name, Path = drive.RootDirectory.FullName })
                .OrderBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase);

        var roots = new List<FilesystemEntry>();
        if (homePath is not null)
            roots.Add(new FilesystemEntry { DisplayName = "Home", Path = homePath });
        roots.Add(new FilesystemEntry { DisplayName = "/", Path = "/" });
        if (OperatingSystem.IsMacOS() && Directory.Exists("/Volumes"))
            roots.Add(new FilesystemEntry { DisplayName = "Volumes", Path = "/Volumes" });
        return roots;
    }

    private static bool IsReadyDrive(DriveInfo drive)
    {
        try
        {
            return drive.IsReady;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static List<FilesystemEntry> ReadSubdirectories(string fullPath)
    {
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System,
        };
        var entries = new List<FilesystemEntry>();
        foreach (var dir in new DirectoryInfo(fullPath).EnumerateDirectories("*", options))
        {
            try
            {
                if (dir.LinkTarget is not null)
                    continue;
                entries.Add(new FilesystemEntry { DisplayName = dir.Name, Path = dir.FullName });
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Skip unreadable or inaccessible directory entries.
            }
        }
        entries.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.DisplayName, b.DisplayName));
        return entries;
    }
}
