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

    [Capability("Create a scoped API key for the current principal.")]
    public object CreateApiKey(string displayName, string maxMode, string? scopedSpace = null, int? ttlHours = null) =>
        Authority.CreateApiKey(Actor, displayName, IdentityStore.ParseMode(maxMode), scopedSpace, ttlHours);

    [Capability("Revoke an existing API key by ID.")]
    public void RevokeApiKey(string keyId) => Authority.RevokeApiKey(Actor, keyId);
}
