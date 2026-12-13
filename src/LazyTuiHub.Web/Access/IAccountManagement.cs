using LazyTuiHub.Framework;

namespace LazyTuiHub.Web.Access;

public interface IAccountManagement
{
    bool AccessEnabled { get; }
    AccessManagementSnapshot Inspect();
    ManagedUserRecord AddUser(string username, string password);
    ManagedDeviceRecord AssignDeviceOwner(string device, string username);
    IssuedGrantRecord ConfigureGrant(string username, string uri, AccessMode mode);
}
