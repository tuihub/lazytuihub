using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed record AccessPrincipal(
    string User,
    string Space,
    Func<IReadOnlyList<UriGrant>> Grants,
    AccessMode MaxMode = AccessMode.All,
    string? DisplayName = null,
    string? AuthProviderId = null
)
{
    public bool ManagesSpace => Allows(ResourceUri.SpaceRoot(Space), AccessMode.Manage);

    public bool Allows(string uri, AccessMode mode) => (Permissions(uri, Grants()) & mode) == mode;

    public bool IsExplicitlyDenied(string uri, AccessMode mode) => IsExplicitlyDenied(uri, mode, Grants());

    internal AccessMode Permissions(string uri, IReadOnlyList<UriGrant> grants)
    {
        var allowed = AccessMode.None;
        var denied = AccessMode.None;
        foreach (var grant in grants)
        {
            if (!ResourceUri.Covers(grant.Uri, uri))
                continue;
            allowed |= grant.Allow;
            denied |= grant.Deny;
        }
        return (allowed & ~denied) & MaxMode;
    }

    internal static bool IsExplicitlyDenied(string uri, AccessMode mode, IReadOnlyList<UriGrant> grants)
    {
        var denied = AccessMode.None;
        foreach (var grant in grants.Where(grant => ResourceUri.Covers(grant.Uri, uri)))
            denied |= grant.Deny;
        return (denied & mode) != AccessMode.None;
    }
}
