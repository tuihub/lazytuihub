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

    private StoredSpace? StoreFindSpace(string spaceId) => store.FindSpace(spaceId);
}
