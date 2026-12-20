using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Grpc.Core;
using LazyTuiHub.Access;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Execution.V1;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Execution;

internal sealed class WorkerEndpoint(
    IWorkerApi application,
    ResourceAccess access,
    WorkflowRuntime workflows,
    IConfiguration configuration
) : WorkerService.WorkerServiceBase
{
    private readonly HashSet<string> allowedSpaces = ClusterConfiguration.Set(
        configuration.GetSection("Cluster"),
        "AllowedSpaces"
    );

    public override Task<DescribeWorkerResponse> DescribeWorker(
        DescribeWorkerRequest request,
        ServerCallContext context
    ) => application.DescribeWorkerAsync(context.CancellationToken);

    public override async Task<ExecutePacketResponse> ExecutePacket(
        ExecutePacketRequest request,
        ServerCallContext context
    )
    {
        var rawSpace = context.GetHttpContext().Request.Headers[AccessHosting.SpaceHeader].FirstOrDefault();
        var space = string.IsNullOrWhiteSpace(rawSpace) ? ResourceAccess.LocalSpace : rawSpace.Trim();
        if (!ResourceUri.IsSpaceId(space))
            throw RpcErrors.Create(
                StatusCode.InvalidArgument,
                "INVALID_SPACE",
                "The assignment has an invalid workspace space."
            );
        if (allowedSpaces.Count > 0 && !allowedSpaces.Contains(space))
            throw RpcErrors.Create(
                StatusCode.PermissionDenied,
                "SPACE_NOT_ALLOWED",
                "This worker does not accept assignments for the requested workspace space."
            );
        var data = workflows.Registry.DataAccess(request.NodeType);
        IReadOnlyList<UriGrant> grants = data is null ? [] : [new(data.ResolveUri(space), data.Mode)];
        using var assignment = access.Enter(new(request.Instance, space, () => grants, AccessMode.All));
        return await application.ExecutePacketAsync(request, context.CancellationToken);
    }

    public static void Map(WebApplication app, IEndpointRouteBuilder api)
    {
        var cluster = app.Configuration.GetSection("Cluster");
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(ClusterConfiguration.Required(cluster, "Token")));
        var trustedHttp = cluster.GetValue<bool>("AllowInsecureHttp");
        app.Use(
            async (context, next) =>
            {
                if (!trustedHttp && !context.Request.IsHttps)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
                if (
                    !AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var auth)
                    || !string.Equals(auth.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
                    || auth.Parameter is null
                    || !CryptographicOperations.FixedTimeEquals(
                        expected,
                        SHA256.HashData(Encoding.UTF8.GetBytes(auth.Parameter))
                    )
                )
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                await next(context);
            }
        );
        api.MapGrpcService<WorkerEndpoint>();
    }
}
