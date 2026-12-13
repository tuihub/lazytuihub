using LazyTuiHub.Framework;
using LazyTuiHub.Web.Access;

namespace LazyTuiHub.Access;

internal sealed class AccountManagementService(AccountAuthority authority, ResourceAccess access) : IAccountManagement
{
    public bool AccessEnabled => true;

    public AccessManagementSnapshot Inspect() => authority.InspectManagement(access.CurrentPrincipal);

    public ManagedUserRecord AddUser(string username, string password) =>
        authority.CreateUserRecord(access.CurrentPrincipal, username, password);

    public ManagedDeviceRecord AssignDeviceOwner(string device, string username) =>
        authority.AssignDeviceOwnerRecord(access.CurrentPrincipal, device, username);

    public IssuedGrantRecord ConfigureGrant(string username, string uri, AccessMode mode)
    {
        var canonical = ResourceUri.Canonical(uri.Trim());
        var trimmedUser = username.Trim();
        authority.SetGrant(access.CurrentPrincipal, trimmedUser, canonical, mode);
        return new(trimmedUser, canonical, mode.HasFlag(AccessMode.Read), mode.HasFlag(AccessMode.Write));
    }
}
