using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access.Providers;

internal sealed class LocalPermissionProvider(IdentityStore store) : IPermissionProvider
{
    public const string ProviderId = "local";

    public string Id => ProviderId;
    public bool SupportsDirectGrants => false;

    public IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment
    ) =>
        store
            .ListSpaces()
            .Select(space => new AccessibleSpace(
                space.Id,
                space.DisplayName,
                string.Equals(space.Id, ResourceAccess.LocalSpace, StringComparison.Ordinal),
                CanManage: true,
                IsShared: false
            ))
            .ToArray();

    public IReadOnlyList<UriGrant> ResolveGrants(
        AuthenticatedSubject subject,
        string targetSpace,
        AccessRequestEnvironment environment
    )
    {
        if (store.FindSpace(targetSpace) is null)
            return [];
        return [new(ResourceUri.SpaceRoot(targetSpace), AccessMode.All), new(ResourceUri.CoreRoot, AccessMode.All)];
    }

    public ValueTask<AuthorizationFlowRecord> InitiateAuthorizationAsync(
        AuthenticatedSubject actor,
        AuthorizationRequest request,
        AccessRequestEnvironment environment,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);
        if (request.Mode == AccessMode.None)
            throw new ArgumentException("Authorization mode must not be none.", nameof(request));
        var canonical = ResourceUri.Canonical(request.ResourceUri);
        var now = environment.TimestampUtc;
        return ValueTask.FromResult(
            new AuthorizationFlowRecord(
                Id: Guid.NewGuid().ToString("N"),
                Status: AuthorizationFlowStatus.Approved,
                ResourceUri: canonical,
                Mode: request.Mode,
                IsDeny: request.IsDeny,
                RequesterPrincipalId: actor.PrincipalId,
                RequesterDisplayName: actor.DisplayName,
                TargetSubject: string.IsNullOrWhiteSpace(request.TargetSubject)
                    ? actor.Username
                    : request.TargetSubject.Trim(),
                SubjectKind: GrantControlPolicy.NormalizeSubjectKind(request.SubjectKind),
                Reason: request.Reason,
                ResolutionNote: "Approved automatically in local workspace mode.",
                ExternalUrl: null,
                CreatedAt: now,
                UpdatedAt: now,
                ResolvedAt: now,
                ResolvedBy: ProviderId
            )
        );
    }
}
