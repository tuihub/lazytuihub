using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

internal sealed class DeferredAuthorizationFlowService : IAuthorizationFlowService
{
    private IAuthorizationFlowService? target;

    public void Bind(IAuthorizationFlowService? service) => Volatile.Write(ref target, service);

    private IAuthorizationFlowService RequiredTarget =>
        Volatile.Read(ref target)
        ?? throw new InvalidOperationException("No authorization flow service is active on this host.");

    public ValueTask<AuthorizationFlowRecord> InitiateAsync(
        AuthorizationRequest request,
        CancellationToken cancellationToken = default
    ) => RequiredTarget.InitiateAsync(request, cancellationToken);

    public ValueTask<IReadOnlyList<AuthorizationFlowRecord>> ListAsync(
        AuthorizationFlowQuery? query = null,
        CancellationToken cancellationToken = default
    ) => RequiredTarget.ListAsync(query, cancellationToken);

    public ValueTask<AuthorizationFlowRecord?> GetAsync(string flowId, CancellationToken cancellationToken = default) =>
        RequiredTarget.GetAsync(flowId, cancellationToken);

    public ValueTask<AuthorizationFlowRecord> ResolveAsync(
        string flowId,
        AuthorizationDecision decision,
        CancellationToken cancellationToken = default
    ) => RequiredTarget.ResolveAsync(flowId, decision, cancellationToken);
}
