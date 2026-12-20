using System.Diagnostics.CodeAnalysis;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class ResourceAccess(bool singleSpace, Func<AccessPrincipal?>? sessionPrincipal = null) : IResourceAccess
{
    public const string LocalSpace = IResourceAccess.LocalSpace;

    private static readonly IReadOnlyList<UriGrant> LocalUnrestrictedGrants =
    [
        new(ResourceUri.SpaceRoot(LocalSpace), AccessMode.All),
        new(ResourceUri.CoreRoot, AccessMode.All),
    ];

    private static readonly AccessPrincipal DefaultLocalPrincipal = new(
        LocalSpace,
        LocalSpace,
        static () => LocalUnrestrictedGrants,
        AccessMode.All,
        "local",
        "local"
    );

    private readonly AsyncLocal<AccessPrincipal?> active = new();

    public string Space => CurrentPrincipalOrFallback.Space;
    public bool IsSingleSpace => singleSpace;
    public AccessPrincipal CurrentPrincipal => CurrentPrincipalOrFallback;

    public bool TryGetCurrentPrincipal([NotNullWhen(true)] out AccessPrincipal? principal)
    {
        principal = active.Value ?? sessionPrincipal?.Invoke() ?? (singleSpace ? DefaultLocalPrincipal : null);
        return principal is not null;
    }

    private AccessPrincipal CurrentPrincipalOrFallback =>
        active.Value
        ?? sessionPrincipal?.Invoke()
        ?? (singleSpace ? DefaultLocalPrincipal : throw new AccessRequiredException());

    public IDisposable Enter(AccessPrincipal principal)
    {
        var previous = active.Value;
        active.Value = principal;
        return new Restore(this, previous);
    }

    public bool Allows(string uri, AccessMode mode)
    {
        var principal = active.Value ?? sessionPrincipal?.Invoke();
        if (principal is null)
            return singleSpace ? true : throw new AccessRequiredException();
        return principal.Allows(uri, mode);
    }

    public bool IsExplicitlyDenied(string uri, AccessMode mode)
    {
        var principal = active.Value ?? sessionPrincipal?.Invoke();
        if (principal is null)
            return singleSpace ? false : throw new AccessRequiredException();
        return principal.IsExplicitlyDenied(uri, mode);
    }

    public void Require(string uri, AccessMode mode)
    {
        var principal = active.Value ?? sessionPrincipal?.Invoke();
        if (principal is null)
        {
            if (singleSpace)
                return;
            throw new AccessRequiredException();
        }
        var permissions = principal.Permissions(uri, principal.Grants());
        if ((permissions & mode) == mode)
            return;
        if (!permissions.HasFlag(AccessMode.Read))
            throw new KeyNotFoundException("The requested resource does not exist.");
        throw new AccessDeniedException();
    }

    public IReadOnlyDictionary<string, AccessMode> Check(IEnumerable<string> uris)
    {
        var principal = active.Value ?? sessionPrincipal?.Invoke();
        if (principal is null)
        {
            if (singleSpace)
                return uris.Distinct(StringComparer.Ordinal)
                    .ToDictionary(uri => uri, _ => AccessMode.All, StringComparer.Ordinal);
            throw new AccessRequiredException();
        }

        var grants = principal.Grants();
        return uris.Distinct(StringComparer.Ordinal)
            .ToDictionary(uri => uri, uri => principal.Permissions(uri, grants), StringComparer.Ordinal);
    }

    public IReadOnlyList<UriGrant> Within(string scope)
    {
        var principal = active.Value ?? sessionPrincipal?.Invoke();
        if (principal is null)
        {
            if (singleSpace)
                return [new(scope, AccessMode.All)];
            throw new AccessRequiredException();
        }

        var grants = principal.Grants();
        var effective = principal.Permissions(scope, grants);
        var children = grants.Where(grant =>
            ResourceUri.Covers(scope, grant.Uri) && !string.Equals(scope, grant.Uri, StringComparison.Ordinal)
        );
        return effective == AccessMode.None ? children.ToArray() : [new(scope, effective), .. children];
    }

    public CollectionReadScope ReadScope(string collection)
    {
        var principal = active.Value ?? sessionPrincipal?.Invoke();
        if (principal is null)
        {
            if (singleSpace)
                return CollectionReadScope.Unrestricted;
            throw new AccessRequiredException();
        }

        var grants = principal.Grants();
        var baseRead = principal.Permissions(collection, grants).HasFlag(AccessMode.Read);
        var collectionSegments = ResourceUri.Segments(collection);
        var prefixLength = collectionSegments.Length;
        var directChildIds = grants
            .Where(grant =>
                ResourceUri.Covers(collection, grant.Uri)
                && !string.Equals(collection, grant.Uri, StringComparison.Ordinal)
            )
            .Select(grant => ResourceUri.Segments(grant.Uri))
            .Where(parts => parts.Length == prefixLength + 1)
            .Select(parts => parts[^1])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        if (baseRead)
        {
            var excluded = directChildIds
                .Where(childId =>
                    !principal
                        .Permissions(ResourceUri.Create([.. collectionSegments, childId]), grants)
                        .HasFlag(AccessMode.Read)
                )
                .ToArray();
            return excluded.Length == 0 ? CollectionReadScope.Unrestricted : new(null, excluded);
        }

        var included = directChildIds
            .Where(childId =>
                principal
                    .Permissions(ResourceUri.Create([.. collectionSegments, childId]), grants)
                    .HasFlag(AccessMode.Read)
            )
            .ToArray();
        return included.Length == 0 ? CollectionReadScope.Empty : new(included, null);
    }

    // Null represents base read access to the whole collection (check ReadScope/ExcludedChildren for denies).
    // A non-null result contains the direct child identifiers covered by effective read grants.
    public string[]? ReadableChildren(string collection) => ReadScope(collection).IncludedIds;

    public string[]? ExcludedChildren(string collection) => ReadScope(collection).ExcludedIds;

    private sealed class Restore(ResourceAccess owner, AccessPrincipal? previous) : IDisposable
    {
        public void Dispose() => owner.active.Value = previous;
    }
}
