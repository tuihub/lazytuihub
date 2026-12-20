namespace LazyTuiHub.Sdk;

public interface IAuthorizationFlowService
{
    ValueTask<AuthorizationFlowRecord> InitiateAsync(
        AuthorizationRequest request,
        CancellationToken cancellationToken = default
    );

    ValueTask<IReadOnlyList<AuthorizationFlowRecord>> ListAsync(
        AuthorizationFlowQuery? query = null,
        CancellationToken cancellationToken = default
    );

    ValueTask<AuthorizationFlowRecord?> GetAsync(string flowId, CancellationToken cancellationToken = default);

    ValueTask<AuthorizationFlowRecord> ResolveAsync(
        string flowId,
        AuthorizationDecision decision,
        CancellationToken cancellationToken = default
    );
}
