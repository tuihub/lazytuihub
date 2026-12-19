using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Access.V1;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Access;

internal sealed class SessionEndpoint(AccountAuthority authority, TimeProvider clock)
    : SessionService.SessionServiceBase
{
    public override Task<InspectSessionResponse> InspectSession(
        InspectSessionRequest request,
        ServerCallContext context
    )
    {
        try
        {
            return Task.FromResult(Inspect(context));
        }
        catch (AccessRequiredException)
        {
            throw RpcErrors.Create(StatusCode.Unauthenticated, "SESSION_EXPIRED", "The session is no longer valid.");
        }
    }

    private InspectSessionResponse Inspect(ServerCallContext context)
    {
        var httpContext = context.GetHttpContext();
        var auth =
            httpContext.Items.TryGetValue(AccessHosting.AuthenticatedContextKey, out var cached)
            && cached is AuthenticatedContext existing
                ? existing
                : authority.AuthenticateEnvironment(AccessHosting.BuildEnvironment(httpContext, clock));
        var identity = authority.BuildIdentity(auth);
        var result = new InspectSessionResponse
        {
            Username = identity.Username,
            Space = identity.Space,
            ExpireTime = identity.Expires is { } expires ? Timestamp.FromDateTimeOffset(expires) : null,
            ManagesSpace = identity.ManagesSpace,
            PrincipalId = identity.PrincipalId,
            MaxMode = identity.MaxMode,
        };
        result.Grants.AddRange(
            identity.Grants.Select(grant => new SessionGrant
            {
                Uri = grant.Uri,
                CanRead = grant.CanRead,
                CanWrite = grant.CanWrite,
                CanManage = grant.CanManage,
                Denied = grant.IsDeny,
            })
        );
        return result;
    }

    public override Task<AuthenticateUserResponse> AuthenticateUser(
        AuthenticateUserRequest request,
        ServerCallContext context
    )
    {
        try
        {
            var result = authority.Login(request.Username, request.Password);
            return Task.FromResult(
                new AuthenticateUserResponse
                {
                    Token = result.Token,
                    Space = result.Space,
                    ExpireTime = Timestamp.FromDateTimeOffset(result.Expires),
                }
            );
        }
        catch (AccessRequiredException)
        {
            throw RpcErrors.Create(StatusCode.Unauthenticated, "INVALID_CREDENTIALS", "The credentials are invalid.");
        }
    }

    public override Task<RevokeSessionResponse> RevokeSession(RevokeSessionRequest request, ServerCallContext context)
    {
        if (AccessHosting.Token(context.GetHttpContext().Request) is { } token)
            authority.RevokeSession(token);
        return Task.FromResult(new RevokeSessionResponse());
    }
}
