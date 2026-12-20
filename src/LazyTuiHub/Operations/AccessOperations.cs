using LazyTuiHub.Access;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Operations;

internal sealed class AccessOperations(AccountAuthority authority, ClientSession session)
    : LocalSignIn(authority, session)
{
    private string Session => Identity.Token ?? throw new AccessRequiredException();
    private AccessPrincipal Actor => Authority.Authenticate(Session);

    [Capability("Sign out and revoke the current session.")]
    public void Logout()
    {
        Authority.RevokeSession(Session);
        Identity.SignOut();
    }

    [Capability("Create a user and their personal workspace space.")]
    public object CreateUser(string username, SecretInput password)
    {
        var (user, space) = Authority.CreateUser(Actor, username, password.Read());
        return new { user, space };
    }

    [Capability("Create a new workspace data space.")]
    public object CreateSpace(string displayName, string? spaceId = null, bool shared = false) =>
        Authority.CreateWorkspaceSpace(Actor, displayName, spaceId, shared);

    [Capability("Assign the owner of a device.")]
    public void SetDeviceOwner(string device, string username) => Authority.SetDeviceOwner(Actor, device, username);

    [Capability("Grant or deny access to a resource URI for a user or group.")]
    public object Grant(
        string username,
        string uri,
        string mode,
        string subjectKind = IdentityStore.PrincipalSubjectKind,
        bool deny = false
    ) => Authority.SetGrant(Actor, username, uri, IdentityStore.ParseMode(mode), subjectKind, deny);

    [Capability("Remove an explicit resource rule.")]
    public void Revoke(string username, string uri, string subjectKind = IdentityStore.PrincipalSubjectKind) =>
        Authority.SetGrant(Actor, username, uri, AccessMode.None, subjectKind);

    [Capability("Initiate an asynchronous authorization flow for a resource URI.")]
    public ValueTask<AuthorizationFlowRecord> RequestAuthorization(
        string uri,
        string mode,
        string? targetSubject = null,
        string subjectKind = IdentityStore.PrincipalSubjectKind,
        bool deny = false,
        string? reason = null,
        CancellationToken cancellationToken = default
    ) =>
        Authority.InitiateAuthorizationAsync(
            Actor,
            new(uri, IdentityStore.ParseMode(mode), targetSubject, subjectKind, deny, reason),
            cancellationToken: cancellationToken
        );

    [Capability("List authorization flows visible to the current principal.")]
    public ValueTask<IReadOnlyList<AuthorizationFlowRecord>> ListAuthorizations(
        string? status = null,
        string? uriPrefix = null,
        bool pendingForApprover = false,
        int limit = 100,
        CancellationToken cancellationToken = default
    ) =>
        Authority.ListAuthorizationFlowsAsync(
            Actor,
            new(
                string.IsNullOrWhiteSpace(status) ? null : IdentityStore.ParseFlowStatus(status),
                string.IsNullOrWhiteSpace(uriPrefix) ? null : uriPrefix.Trim(),
                pendingForApprover,
                limit
            ),
            cancellationToken: cancellationToken
        );

    [Capability("Approve, deny, or cancel a pending authorization flow.")]
    public ValueTask<AuthorizationFlowRecord> ResolveAuthorization(
        string flowId,
        string action,
        string? note = null,
        CancellationToken cancellationToken = default
    ) =>
        Authority.ResolveAuthorizationFlowAsync(
            Actor,
            flowId,
            new(IdentityStore.ParseDecisionAction(action), note),
            cancellationToken: cancellationToken
        );

    [Capability("Create a scoped API key for the current principal.")]
    public object CreateApiKey(string displayName, string maxMode, string? scopedSpace = null, int? ttlHours = null) =>
        Authority.CreateApiKey(Actor, displayName, IdentityStore.ParseMode(maxMode), scopedSpace, ttlHours);

    [Capability("Revoke an existing API key by ID.")]
    public void RevokeApiKey(string keyId) => Authority.RevokeApiKey(Actor, keyId);
}
