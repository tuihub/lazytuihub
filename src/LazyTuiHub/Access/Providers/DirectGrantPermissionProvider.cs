using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.Data.Sqlite;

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
        if (!GrantControlPolicy.TryResolveControl(canonical, out _, out _, out _))
            throw new ArgumentException($"Resource URI '{canonical}' does not support grants.", nameof(request));

        var subjectKind = GrantControlPolicy.NormalizeSubjectKind(request.SubjectKind);
        var targetName = string.IsNullOrWhiteSpace(request.TargetSubject)
            ? actor.Username
            : request.TargetSubject.Trim();
        var now = environment.TimestampUtc;
        var canApproveImmediately = CanControlResource(actor, canonical, environment);

        if (canApproveImmediately)
        {
            var approved = new AuthorizationFlowRecord(
                Id: Guid.NewGuid().ToString("N"),
                Status: AuthorizationFlowStatus.Approved,
                ResourceUri: canonical,
                Mode: request.Mode,
                IsDeny: request.IsDeny,
                RequesterPrincipalId: actor.PrincipalId,
                RequesterDisplayName: actor.DisplayName,
                TargetSubject: targetName,
                SubjectKind: subjectKind,
                Reason: request.Reason,
                ResolutionNote: "Approved immediately by resource manager.",
                ExternalUrl: null,
                CreatedAt: now,
                UpdatedAt: now,
                ResolvedAt: now,
                ResolvedBy: actor.Username
            );
            Store.InsertAuthorizationFlow(approved, (connection, transaction) =>
                ApplyApprovedRule(connection, transaction, approved)
            );
            return ValueTask.FromResult(approved);
        }

        var pending = new AuthorizationFlowRecord(
            Id: Guid.NewGuid().ToString("N"),
            Status: AuthorizationFlowStatus.Pending,
            ResourceUri: canonical,
            Mode: request.Mode,
            IsDeny: request.IsDeny,
            RequesterPrincipalId: actor.PrincipalId,
            RequesterDisplayName: actor.DisplayName,
            TargetSubject: targetName,
            SubjectKind: subjectKind,
            Reason: request.Reason,
            ResolutionNote: null,
            ExternalUrl: null,
            CreatedAt: now,
            UpdatedAt: now,
            ResolvedAt: null,
            ResolvedBy: null
        );
        Store.InsertAuthorizationFlow(pending);
        return ValueTask.FromResult(pending);
    }

    public ValueTask<IReadOnlyList<AuthorizationFlowRecord>> ListAuthorizationFlowsAsync(
        AuthenticatedSubject actor,
        AuthorizationFlowQuery query,
        AccessRequestEnvironment environment,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(query);
        var effectiveStatus = query.PendingForApprover ? AuthorizationFlowStatus.Pending : query.Status;
        var candidates = Store.ListAuthorizationFlows(effectiveStatus, query.ResourceUriPrefix, query.Limit);
        var visible = new List<AuthorizationFlowRecord>();
        foreach (var flow in candidates)
        {
            var isApprover = CanControlResource(actor, flow.ResourceUri, environment);
            if (query.PendingForApprover)
            {
                if (isApprover)
                    visible.Add(flow);
                continue;
            }
            if (string.Equals(flow.RequesterPrincipalId, actor.PrincipalId, StringComparison.Ordinal) || isApprover)
                visible.Add(flow);
        }
        return ValueTask.FromResult<IReadOnlyList<AuthorizationFlowRecord>>(visible);
    }

    public ValueTask<AuthorizationFlowRecord?> GetAuthorizationFlowAsync(
        AuthenticatedSubject actor,
        string flowId,
        AccessRequestEnvironment environment,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(flowId);
        var flow = Store.FindAuthorizationFlow(flowId.Trim());
        if (flow is null)
            return ValueTask.FromResult<AuthorizationFlowRecord?>(null);
        var visible =
            string.Equals(flow.RequesterPrincipalId, actor.PrincipalId, StringComparison.Ordinal)
            || CanControlResource(actor, flow.ResourceUri, environment);
        return ValueTask.FromResult(visible ? flow : null);
    }

    public ValueTask<AuthorizationFlowRecord> ResolveAuthorizationFlowAsync(
        AuthenticatedSubject actor,
        string flowId,
        AuthorizationDecision decision,
        AccessRequestEnvironment environment,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(flowId);
        ArgumentNullException.ThrowIfNull(decision);

        var existing = Store.FindAuthorizationFlow(flowId.Trim())
            ?? throw new KeyNotFoundException($"Authorization flow '{flowId}' was not found.");
        var isApprover = CanControlResource(actor, existing.ResourceUri, environment);
        var isRequester = string.Equals(existing.RequesterPrincipalId, actor.PrincipalId, StringComparison.Ordinal);

        if (decision.Action == AuthorizationDecisionAction.Cancel)
        {
            if (!isRequester && !isApprover)
                throw new AccessDeniedException();
            var cancelled = Store.ResolveAuthorizationFlow(
                existing.Id,
                AuthorizationFlowStatus.Cancelled,
                decision.Note,
                actor.Username,
                environment.TimestampUtc
            );
            return ValueTask.FromResult(cancelled);
        }

        if (!isApprover)
            throw new AccessDeniedException();

        var nextStatus =
            decision.Action == AuthorizationDecisionAction.Approve
                ? AuthorizationFlowStatus.Approved
                : AuthorizationFlowStatus.Denied;

        var resolved = Store.ResolveAuthorizationFlow(
            existing.Id,
            nextStatus,
            decision.Note,
            actor.Username,
            environment.TimestampUtc,
            nextStatus == AuthorizationFlowStatus.Approved ? ApplyApprovedRule : null
        );
        return ValueTask.FromResult(resolved);
    }

    protected virtual IReadOnlyList<StoredPolicyRule> CollectSubjectRules(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment
    ) => Store.ListRulesForSubjects(IdentityStore.PrincipalSubjectKind, [subject.PrincipalId]);

    private bool CanControlResource(AuthenticatedSubject actor, string uri, AccessRequestEnvironment environment)
    {
        if (!GrantControlPolicy.TryResolveControl(uri, out var controlUri, out var controlMode, out var scopedSpace))
            return false;
        if ((actor.MaxMode & controlMode) != controlMode)
            return false;
        if (
            scopedSpace is not null
            && actor.PinnedSpace is { } pinned
            && !string.Equals(pinned, scopedSpace, StringComparison.Ordinal)
        )
            return false;

        var targetSpace = scopedSpace ?? actor.DefaultSpace ?? ResourceAccess.LocalSpace;
        var grants = ResolveGrants(actor, targetSpace, environment);
        var principal = new AccessPrincipal(actor.PrincipalId, targetSpace, () => grants, actor.MaxMode);
        if (principal.Allows(controlUri, controlMode))
            return true;
        return scopedSpace is not null
            && Store.FindSpace(scopedSpace) is { OwnerPrincipal: null }
            && principal.Allows(AccountAuthority.SpacesUri, AccessMode.Manage);
    }

    private static void ApplyApprovedRule(
        SqliteConnection connection,
        SqliteTransaction transaction,
        AuthorizationFlowRecord flow
    )
    {
        var subjectId = ResolveSubjectId(connection, transaction, flow.SubjectKind, flow.TargetSubject);
        var (existingAllow, existingDeny) = ReadExistingRule(
            connection,
            transaction,
            flow.SubjectKind,
            subjectId,
            flow.ResourceUri
        );
        var nextAllow = flow.IsDeny ? existingAllow : (existingAllow | flow.Mode);
        var nextDeny = flow.IsDeny ? (existingDeny | flow.Mode) : (existingDeny & ~flow.Mode);
        IdentityStore.WritePolicyRule(
            connection,
            transaction,
            flow.SubjectKind,
            subjectId,
            flow.ResourceUri,
            nextAllow,
            nextDeny
        );
    }

    private static string ResolveSubjectId(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string subjectKind,
        string targetSubject
    )
    {
        if (!string.Equals(subjectKind, IdentityStore.PrincipalSubjectKind, StringComparison.Ordinal))
            return targetSubject;
        var principal = IdentityStore.FindPrincipalByName(connection, transaction, targetSubject)
            ?? IdentityStore.FindPrincipalById(connection, transaction, targetSubject)
            ?? throw new KeyNotFoundException($"Unknown user '{targetSubject}'.");
        return principal.Id;
    }

    private static (AccessMode Allow, AccessMode Deny) ReadExistingRule(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string subjectKind,
        string subjectId,
        string uri
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            SELECT allow_mode, deny_mode
            FROM _sys_access_policy_rules
            WHERE subject_kind = $kind AND subject_id = $subject AND uri = $uri
            """;
        cmd.AddValues(("$kind", subjectKind), ("$subject", subjectId), ("$uri", uri));
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return (AccessMode.None, AccessMode.None);
        return ((AccessMode)reader.GetInt64(0), (AccessMode)reader.GetInt64(1));
    }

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
