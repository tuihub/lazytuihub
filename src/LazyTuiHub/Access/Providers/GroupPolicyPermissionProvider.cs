using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access.Providers;

internal sealed class GroupPolicyPermissionProvider : DirectGrantPermissionProvider
{
    public new const string ProviderId = "group-policy";

    private readonly Dictionary<string, HashSet<string>> configuredMembers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<StoredPolicyRule>> configuredRules = new(StringComparer.Ordinal);

    public GroupPolicyPermissionProvider(IdentityStore store, IConfiguration configuration)
        : base(store)
    {
        var groupsSection = configuration.GetSection("Access:Groups");
        foreach (var groupSection in groupsSection.GetChildren())
        {
            var groupId = groupSection.Key.Trim();
            if (groupId.Length == 0)
                continue;
            var members = (groupSection.GetSection("Members").Get<string[]>() ?? [])
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Select(item => item.Trim())
                .ToHashSet(StringComparer.Ordinal);
            if (members.Count > 0)
                configuredMembers[groupId] = members;

            var parsedRules = ParseConfiguredRules(groupId, groupSection);
            if (parsedRules.Count > 0)
                configuredRules[groupId] = parsedRules;
        }
    }

    public override string Id => ProviderId;

    protected override IReadOnlyList<StoredPolicyRule> CollectSubjectRules(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment
    )
    {
        var rules = new List<StoredPolicyRule>(base.CollectSubjectRules(subject, environment));
        var groups = ResolveGroups(subject);
        if (groups.Count == 0)
            return rules;

        rules.AddRange(Store.ListRulesForSubjects(IdentityStore.GroupSubjectKind, groups));
        foreach (var group in groups)
        {
            if (configuredRules.TryGetValue(group, out var extra))
                rules.AddRange(extra);
        }
        return rules;
    }

    private HashSet<string> ResolveGroups(AuthenticatedSubject subject)
    {
        var groups = new HashSet<string>(StringComparer.Ordinal);
        if (subject.Groups is not null)
        {
            foreach (var group in subject.Groups)
                groups.Add(group);
        }
        foreach (var (groupId, members) in configuredMembers)
        {
            if (members.Contains(subject.Username) || members.Contains(subject.PrincipalId))
                groups.Add(groupId);
        }
        return groups;
    }

    private static List<StoredPolicyRule> ParseConfiguredRules(string groupId, IConfigurationSection section)
    {
        var rules = new List<StoredPolicyRule>();
        foreach (var item in section.GetSection("Rules").GetChildren())
        {
            var uri = item["Uri"]?.Trim();
            if (string.IsNullOrEmpty(uri))
                continue;
            var canonical = ResourceUri.Canonical(uri);
            var allow = string.IsNullOrWhiteSpace(item["Allow"])
                ? AccessMode.None
                : IdentityStore.ParseMode(item["Allow"]!);
            var deny = string.IsNullOrWhiteSpace(item["Deny"])
                ? AccessMode.None
                : IdentityStore.ParseMode(item["Deny"]!);
            if (allow == AccessMode.None && deny == AccessMode.None)
                continue;
            rules.Add(new(IdentityStore.GroupSubjectKind, groupId, canonical, allow, deny));
        }
        return rules;
    }
}
