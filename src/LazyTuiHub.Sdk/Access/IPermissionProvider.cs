namespace LazyTuiHub.Sdk;

public interface IPermissionProvider
{
    string Id { get; }
    bool SupportsDirectGrants => false;

    IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment
    );

    IReadOnlyList<UriGrant> ResolveGrants(
        AuthenticatedSubject subject,
        string targetSpace,
        AccessRequestEnvironment environment
    );

    ValueTask<AuthorizationFlowRecord> InitiateAuthorizationAsync(
        AuthenticatedSubject actor,
        AuthorizationRequest request,
        AccessRequestEnvironment environment,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);
        var now = environment.TimestampUtc;
        var canonical = ResourceUri.Canonical(request.ResourceUri);
        return ValueTask.FromResult(
            new AuthorizationFlowRecord(
                Id: Guid.NewGuid().ToString("N"),
                Status: AuthorizationFlowStatus.Denied,
                ResourceUri: canonical,
                Mode: request.Mode,
                IsDeny: request.IsDeny,
                RequesterPrincipalId: actor.PrincipalId,
                RequesterDisplayName: actor.DisplayName,
                TargetSubject: string.IsNullOrWhiteSpace(request.TargetSubject)
                    ? actor.Username
                    : request.TargetSubject.Trim(),
                SubjectKind: string.IsNullOrWhiteSpace(request.SubjectKind) ? "principal" : request.SubjectKind.Trim(),
                Reason: request.Reason,
                ResolutionNote: $"Permission provider '{Id}' does not support interactive authorization flows.",
                ExternalUrl: null,
                CreatedAt: now,
                UpdatedAt: now,
                ResolvedAt: now,
                ResolvedBy: Id
            )
        );
    }

    ValueTask<IReadOnlyList<AuthorizationFlowRecord>> ListAuthorizationFlowsAsync(
        AuthenticatedSubject actor,
        AuthorizationFlowQuery query,
        AccessRequestEnvironment environment,
        CancellationToken cancellationToken = default
    ) => ValueTask.FromResult<IReadOnlyList<AuthorizationFlowRecord>>([]);

    ValueTask<AuthorizationFlowRecord?> GetAuthorizationFlowAsync(
        AuthenticatedSubject actor,
        string flowId,
        AccessRequestEnvironment environment,
        CancellationToken cancellationToken = default
    ) => ValueTask.FromResult<AuthorizationFlowRecord?>(null);

    ValueTask<AuthorizationFlowRecord> ResolveAuthorizationFlowAsync(
        AuthenticatedSubject actor,
        string flowId,
        AuthorizationDecision decision,
        AccessRequestEnvironment environment,
        CancellationToken cancellationToken = default
    ) => throw new AccessDeniedException();
}
