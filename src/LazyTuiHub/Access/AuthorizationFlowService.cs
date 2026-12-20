using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access;

internal sealed class AuthorizationFlowService(
    AccountAuthority authority,
    ResourceAccess access,
    IHttpContextAccessor httpContextAccessor
) : IAuthorizationFlowService
{
    public ValueTask<AuthorizationFlowRecord> InitiateAsync(
        AuthorizationRequest request,
        CancellationToken cancellationToken = default
    ) =>
        authority.InitiateAuthorizationAsync(access.CurrentPrincipal, request, CurrentAuthContext(), cancellationToken);

    public ValueTask<IReadOnlyList<AuthorizationFlowRecord>> ListAsync(
        AuthorizationFlowQuery? query = null,
        CancellationToken cancellationToken = default
    ) =>
        authority.ListAuthorizationFlowsAsync(
            access.CurrentPrincipal,
            query ?? new(),
            CurrentAuthContext(),
            cancellationToken
        );

    public ValueTask<AuthorizationFlowRecord?> GetAsync(string flowId, CancellationToken cancellationToken = default) =>
        authority.GetAuthorizationFlowAsync(access.CurrentPrincipal, flowId, CurrentAuthContext(), cancellationToken);

    public ValueTask<AuthorizationFlowRecord> ResolveAsync(
        string flowId,
        AuthorizationDecision decision,
        CancellationToken cancellationToken = default
    ) =>
        authority.ResolveAuthorizationFlowAsync(
            access.CurrentPrincipal,
            flowId,
            decision,
            CurrentAuthContext(),
            cancellationToken
        );

    private AuthenticatedContext? CurrentAuthContext() =>
        httpContextAccessor.HttpContext?.Items.TryGetValue(AccessHosting.AuthenticatedContextKey, out var obj) == true
        && obj is AuthenticatedContext existing
            ? existing
            : null;
}
