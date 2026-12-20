using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Control.V1;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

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
                    hits.Select(item =>
                        ControlProtoMappers.ToWorkspaceSearchHit(item.PluginId, item.Hit, item.TargetPath)
                    )
                );
                return response;
            },
            logger
        );

    public override Task<AddWorkspaceSpaceResponse> AddWorkspaceSpace(
        AddWorkspaceSpaceRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    if (string.IsNullOrWhiteSpace(request.DisplayName))
                        throw RpcErrors.Create(
                            StatusCode.InvalidArgument,
                            "INVALID_SPACE",
                            "A space display name is required."
                        );
                    var created = accessManagement.CreateWorkspaceSpace(
                        request.DisplayName,
                        string.IsNullOrWhiteSpace(request.SpaceId) ? null : request.SpaceId,
                        request.Shared
                    );
                    broadcaster.Publish("host", AccessChangedEvent);
                    return new AddWorkspaceSpaceResponse { Space = ControlProtoMappers.ToSpaceInfo(created) };
                },
                logger
            )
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
                    broadcaster.Publish("host", AccessChangedEvent);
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
                    broadcaster.Publish("host", AccessChangedEvent);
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
                    var subjectKind = string.IsNullOrWhiteSpace(request.SubjectKind)
                        ? "principal"
                        : request.SubjectKind;
                    var updated = accessManagement.ConfigureGrant(
                        request.Username,
                        request.Uri,
                        mode,
                        subjectKind,
                        request.Denied
                    );
                    broadcaster.Publish("host", AccessChangedEvent);
                    return new ConfigureAccessGrantResponse
                    {
                        Username = updated.Username,
                        Uri = updated.Uri,
                        CanRead = updated.CanRead,
                        CanWrite = updated.CanWrite,
                        CanManage = updated.CanManage,
                        Denied = updated.IsDeny,
                        SubjectKind = updated.SubjectKind,
                    };
                },
                logger
            )
        );

    public override Task<IssueAccessApiKeyResponse> IssueAccessApiKey(
        IssueAccessApiKeyRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    if (string.IsNullOrWhiteSpace(request.DisplayName) || string.IsNullOrWhiteSpace(request.MaxMode))
                        throw RpcErrors.Create(
                            StatusCode.InvalidArgument,
                            "INVALID_API_KEY",
                            "Display name and max mode are required."
                        );
                    int? ttlHours = null;
                    if (request.ExpireTime is not null)
                    {
                        var remaining = request.ExpireTime.ToDateTimeOffset() - DateTimeOffset.UtcNow;
                        if (remaining <= TimeSpan.Zero)
                            throw RpcErrors.Create(
                                StatusCode.InvalidArgument,
                                "INVALID_API_KEY",
                                "API key expiration must be in the future."
                            );
                        ttlHours = Math.Max(1, (int)Math.Ceiling(remaining.TotalHours));
                    }
                    var issued = accessManagement.CreateApiKey(
                        request.DisplayName,
                        ParseGrantMode(request.MaxMode),
                        string.IsNullOrWhiteSpace(request.ScopedSpace) ? null : request.ScopedSpace,
                        ttlHours
                    );
                    broadcaster.Publish("host", AccessChangedEvent);
                    return new IssueAccessApiKeyResponse
                    {
                        Token = issued.Token,
                        ApiKey = ControlProtoMappers.ToManagedApiKeyInfo(issued.ApiKey),
                    };
                },
                logger
            )
        );

    public override Task<RevokeAccessApiKeyResponse> RevokeAccessApiKey(
        RevokeAccessApiKeyRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    if (string.IsNullOrWhiteSpace(request.KeyId))
                        throw RpcErrors.Create(
                            StatusCode.InvalidArgument,
                            "INVALID_API_KEY",
                            "API key ID is required."
                        );
                    accessManagement.RevokeApiKey(request.KeyId);
                    broadcaster.Publish("host", AccessChangedEvent);
                    return new RevokeAccessApiKeyResponse();
                },
                logger
            )
        );

    private static AccessMode ParseGrantMode(string mode) =>
        mode.Trim().ToUpperInvariant() switch
        {
            "READ" => AccessMode.Read,
            "WRITE" => AccessMode.Write,
            "READ-WRITE" or "READWRITE" => AccessMode.ReadWrite,
            "MANAGE" => AccessMode.Manage,
            "ALL" => AccessMode.All,
            "NONE" => AccessMode.None,
            _ => throw new ArgumentException("Choose read, write, read-write, manage, all, or none.", nameof(mode)),
        };
}
