using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Control.V1;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Web.Endpoints;

internal sealed partial class ControlServiceEndpoint
{
    private const string AccessChangedEvent = "access.changed";

    public override Task<QueryWorkspaceResponse> QueryWorkspace(
        QueryWorkspaceRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var hits = await plugins.SearchAsync(
                    request.Query ?? string.Empty,
                    request.LimitPerPlugin,
                    services,
                    context.CancellationToken
                );
                var response = new QueryWorkspaceResponse();
                response.Hits.AddRange(
                    hits.Select(item => ControlProtoMappers.ToWorkspaceSearchHit(item.PluginId, item.Hit))
                );
                return response;
            },
            logger
        );

    public override Task<InspectAccessResponse> InspectAccess(
        InspectAccessRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(() => ControlProtoMappers.ToInspectAccessResponse(accessManagement.Inspect()), logger)
        );

    public override Task<AddAccessUserResponse> AddAccessUser(
        AddAccessUserRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrEmpty(request.Password))
                        throw RpcErrors.Create(
                            StatusCode.InvalidArgument,
                            "INVALID_USER",
                            "Both username and password are required."
                        );
                    var created = accessManagement.AddUser(request.Username, request.Password);
                    broadcaster.Publish(
                        "host",
                        AccessChangedEvent,
                        new { action = "add-user", username = created.Username }
                    );
                    return new AddAccessUserResponse { User = ControlProtoMappers.ToManagedUserInfo(created) };
                },
                logger
            )
        );

    public override Task<AssignDeviceOwnerResponse> AssignDeviceOwner(
        AssignDeviceOwnerRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    if (string.IsNullOrWhiteSpace(request.Device) || string.IsNullOrWhiteSpace(request.Username))
                        throw RpcErrors.Create(
                            StatusCode.InvalidArgument,
                            "INVALID_DEVICE_ASSIGNMENT",
                            "Both device and username are required."
                        );
                    var updated = accessManagement.AssignDeviceOwner(request.Device, request.Username);
                    broadcaster.Publish(
                        "host",
                        AccessChangedEvent,
                        new { action = "assign-device", device = updated.Device }
                    );
                    return new AssignDeviceOwnerResponse { Device = ControlProtoMappers.ToManagedDeviceInfo(updated) };
                },
                logger
            )
        );

    public override Task<ConfigureAccessGrantResponse> ConfigureAccessGrant(
        ConfigureAccessGrantRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    if (
                        string.IsNullOrWhiteSpace(request.Username)
                        || string.IsNullOrWhiteSpace(request.Uri)
                        || string.IsNullOrWhiteSpace(request.Mode)
                    )
                        throw RpcErrors.Create(
                            StatusCode.InvalidArgument,
                            "INVALID_GRANT",
                            "Username, URI, and mode are required."
                        );
                    var mode = ParseGrantMode(request.Mode);
                    var updated = accessManagement.ConfigureGrant(request.Username, request.Uri, mode);
                    broadcaster.Publish(
                        "host",
                        AccessChangedEvent,
                        new { action = "configure-grant", uri = updated.Uri }
                    );
                    return new ConfigureAccessGrantResponse
                    {
                        Username = updated.Username,
                        Uri = updated.Uri,
                        CanRead = updated.CanRead,
                        CanWrite = updated.CanWrite,
                    };
                },
                logger
            )
        );

    private static AccessMode ParseGrantMode(string mode) =>
        mode.Trim().ToLowerInvariant() switch
        {
            "read" => AccessMode.Read,
            "write" => AccessMode.Write,
            "read-write" => AccessMode.Read | AccessMode.Write,
            "none" => AccessMode.None,
            _ => throw new ArgumentException("Choose read, write, read-write, or none.", nameof(mode)),
        };
}
