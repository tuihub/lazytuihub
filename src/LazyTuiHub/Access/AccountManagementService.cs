using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using LazyTuiHub.Web.Access;

namespace LazyTuiHub.Access;

internal sealed class AccountManagementService(
    AccountAuthority authority,
    ResourceAccess access,
    IHttpContextAccessor httpContextAccessor
) : IAccountManagement
{
    public bool AccessEnabled => authority.AccessEnabled;

    public AccessManagementSnapshot Inspect() =>
        authority.InspectManagement(access.CurrentPrincipal, CurrentAuthContext());

    public AccessibleSpace CreateWorkspaceSpace(string displayName, string? spaceId = null, bool isShared = false) =>
        authority.CreateWorkspaceSpace(access.CurrentPrincipal, displayName, spaceId, isShared);

    public ManagedUserRecord AddUser(string username, string password) =>
        authority.CreateUserRecord(access.CurrentPrincipal, username, password);

    public ManagedDeviceRecord AssignDeviceOwner(string device, string username) =>
        authority.AssignDeviceOwnerRecord(access.CurrentPrincipal, device, username);

    public IssuedGrantRecord ConfigureGrant(
        string subject,
        string uri,
        AccessMode mode,
        string subjectKind = IdentityStore.PrincipalSubjectKind,
        bool isDeny = false
    ) => authority.SetGrant(access.CurrentPrincipal, subject, uri, mode, subjectKind, isDeny, CurrentAuthContext());

    private AuthenticatedContext? CurrentAuthContext() =>
        httpContextAccessor.HttpContext?.Items.TryGetValue(AccessHosting.AuthenticatedContextKey, out var obj) == true
        && obj is AuthenticatedContext existing
            ? existing
            : null;

    public IssuedApiKeyRecord CreateApiKey(
        string displayName,
        AccessMode maxMode,
        string? scopedSpace = null,
        int? ttlHours = null
    ) => authority.CreateApiKey(access.CurrentPrincipal, displayName, maxMode, scopedSpace, ttlHours);

    public void RevokeApiKey(string keyId) => authority.RevokeApiKey(access.CurrentPrincipal, keyId);
}
