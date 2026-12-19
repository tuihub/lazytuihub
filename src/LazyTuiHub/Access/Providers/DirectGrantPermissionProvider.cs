using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access.Providers;

internal class DirectGrantPermissionProvider(IdentityStore store) : IPermissionProvider
{
    public const string ProviderId = "direct-grant";

    protected IdentityStore Store { get; } = store;

    public virtual string Id => ProviderId;
    public bool SupportsDirectGrants => true;

    public IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment
    )
    {
        var rules = CollectSubjectRules(subject, environment);
        var defaultSpace = subject.DefaultSpace ?? ResourceAccess.LocalSpace;
        var spaces = Store.ListSpaces();
        var result = new List<AccessibleSpace>();

        foreach (var space in spaces)
        {
            if (
                subject.PinnedSpace is not null
                && !string.Equals(space.Id, subject.PinnedSpace, StringComparison.Ordinal)
            )
                continue;

            var grants = CompileGrantsForSpace(subject, space, rules);
            if (!HasAnySpaceAccess(space.Id, grants, subject.MaxMode))
                continue;
            var principal = new AccessPrincipal(subject.PrincipalId, space.Id, () => grants, subject.MaxMode);
            result.Add(
                new(
                    space.Id,
                    space.DisplayName,
                    string.Equals(space.Id, defaultSpace, StringComparison.Ordinal),
                    principal.ManagesSpace,
                    space.OwnerPrincipal is null
                )
            );
        }

        return result;
    }

    public IReadOnlyList<UriGrant> ResolveGrants(
        AuthenticatedSubject subject,
        string targetSpace,
        AccessRequestEnvironment environment
    )
    {
        var space = Store.FindSpace(targetSpace);
        var rules = CollectSubjectRules(subject, environment);
        return CompileGrantsForSpace(subject, space, rules, targetSpace);
    }

    protected virtual IReadOnlyList<StoredPolicyRule> CollectSubjectRules(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment
    ) => Store.ListRulesForSubjects(IdentityStore.PrincipalSubjectKind, [subject.PrincipalId]);

    private List<UriGrant> CompileGrantsForSpace(
        AuthenticatedSubject subject,
        StoredSpace? space,
        IReadOnlyList<StoredPolicyRule> rules,
        string? explicitTargetSpace = null
    )
    {
        var targetSpace = space?.Id ?? explicitTargetSpace ?? string.Empty;
        var grants = new List<UriGrant>();
        if (space is not null && string.Equals(space.OwnerPrincipal, subject.PrincipalId, StringComparison.Ordinal))
            grants.Add(new(ResourceUri.SpaceRoot(space.Id), AccessMode.All));

        foreach (var device in Store.ListOwnedDevices(subject.PrincipalId))
            grants.Add(new(ResourceUri.DeviceRoot(device), AccessMode.All));

        foreach (var rule in rules.Where(rule => RuleAppliesToSpace(rule.Uri, targetSpace)))
            grants.Add(new(rule.Uri, rule.Allow, rule.Deny));
        return grants;
    }

    private static bool RuleAppliesToSpace(string uri, string targetSpace) =>
        ResourceUri.Segments(uri) is not [var owner, ..]
        || !ResourceUri.IsSpaceId(owner)
        || string.Equals(owner, targetSpace, StringComparison.Ordinal);

    private static bool HasAnySpaceAccess(string spaceId, IReadOnlyList<UriGrant> grants, AccessMode maxMode)
    {
        var root = ResourceUri.SpaceRoot(spaceId);
        var principal = new AccessPrincipal("probe", spaceId, () => grants, maxMode);
        if (principal.Allows(root, AccessMode.Read))
            return true;
        foreach (var grant in grants)
        {
            if (
                grant.Allow != AccessMode.None
                && ResourceUri.Covers(root, grant.Uri)
                && (principal.Allows(grant.Uri, AccessMode.Read) || principal.Allows(grant.Uri, AccessMode.Write))
            )
                return true;
        }
        return false;
    }
}
