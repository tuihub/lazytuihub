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
}
