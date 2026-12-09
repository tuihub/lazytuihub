using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Access.V1;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Access;

internal sealed class SessionEndpoint(AccountAuthority authority) : SessionService.SessionServiceBase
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
        var requestContext = context.GetHttpContext().Request;
        var identity = authority.Inspect(
            AccessHosting.Token(requestContext)!,
            requestContext.Headers[AccessHosting.AccountHeader].FirstOrDefault()
        );
        var result = new InspectSessionResponse
        {
            Username = identity.Username,
            Account = identity.Account,
            ExpireTime = Timestamp.FromDateTimeOffset(identity.Expires),
            OwnsAccount = identity.OwnsAccount,
        };
        result.Grants.AddRange(
            identity.Grants.Select(grant => new SessionGrant
            {
                Uri = grant.Uri,
                CanRead = grant.CanRead,
                CanWrite = grant.CanWrite,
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
                    Account = result.Account,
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
        authority.RevokeSession(AccessHosting.Token(context.GetHttpContext().Request)!);
        return Task.FromResult(new RevokeSessionResponse());
    }
}
