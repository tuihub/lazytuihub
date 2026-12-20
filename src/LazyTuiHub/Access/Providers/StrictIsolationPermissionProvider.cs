using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access.Providers;

internal sealed class StrictIsolationPermissionProvider(IdentityStore store) : IPermissionProvider
{
    public const string ProviderId = "strict-isolation";

    public string Id => ProviderId;
    public bool SupportsDirectGrants => false;

    public IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment
    )
    {
        var defaultSpace = subject.DefaultSpace ?? ResourceAccess.LocalSpace;
        var canManage = subject.MaxMode.HasFlag(AccessMode.Manage);
        return store
            .ListSpaces()
            .Where(space => string.Equals(space.OwnerPrincipal, subject.PrincipalId, StringComparison.Ordinal))
            .Select(space => new AccessibleSpace(
                space.Id,
                space.DisplayName,
                string.Equals(space.Id, defaultSpace, StringComparison.Ordinal),
                canManage,
                IsShared: false
            ))
            .ToArray();
    }

    public IReadOnlyList<UriGrant> ResolveGrants(
        AuthenticatedSubject subject,
        string targetSpace,
        AccessRequestEnvironment environment
    )
    {
        var grants = new List<UriGrant>();
        var space = StoreFindSpace(targetSpace);
        if (space is not null && string.Equals(space.OwnerPrincipal, subject.PrincipalId, StringComparison.Ordinal))
            grants.Add(new(ResourceUri.SpaceRoot(targetSpace), AccessMode.All));

        foreach (var device in store.ListOwnedDevices(subject.PrincipalId))
            grants.Add(new(ResourceUri.DeviceRoot(device), AccessMode.All));

        foreach (
            var rule in store
                .ListRulesForSubjects(IdentityStore.PrincipalSubjectKind, [subject.PrincipalId])
                .Where(rule => ResourceUri.Segments(rule.Uri) is [ResourceUri.CoreAuthority, "system", ..])
        )
            grants.Add(new(rule.Uri, rule.Allow, rule.Deny));

        return grants;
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
        var targetSpace = ResolveSpaceForUri(canonical, actor);
        var grants = ResolveGrants(actor, targetSpace, environment);
        var principal = new AccessPrincipal(actor.PrincipalId, targetSpace, () => grants, actor.MaxMode);
        var isSelf =
            string.IsNullOrWhiteSpace(request.TargetSubject)
            || string.Equals(request.TargetSubject.Trim(), actor.Username, StringComparison.Ordinal);
        var approved = isSelf && !request.IsDeny && principal.Allows(canonical, request.Mode);
        return ValueTask.FromResult(
            new AuthorizationFlowRecord(
                Id: Guid.NewGuid().ToString("N"),
                Status: approved ? AuthorizationFlowStatus.Approved : AuthorizationFlowStatus.Denied,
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
                ResolutionNote: approved
                    ? "Already authorized within personal space."
                    : "Cross-principal and cross-space grants are disabled under strict-isolation.",
                ExternalUrl: null,
                CreatedAt: now,
                UpdatedAt: now,
                ResolvedAt: now,
                ResolvedBy: ProviderId
            )
        );
    }

    private static string ResolveSpaceForUri(string uri, AuthenticatedSubject actor) =>
        ResourceUri.Segments(uri) is [var first, ..] && ResourceUri.IsSpaceId(first)
            ? first
            : (actor.DefaultSpace ?? ResourceAccess.LocalSpace);

    private StoredSpace? StoreFindSpace(string spaceId) => store.FindSpace(spaceId);
}
