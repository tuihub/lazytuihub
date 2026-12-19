using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Web.Access;

public interface IAccountManagement
{
    bool AccessEnabled { get; }
    AccessManagementSnapshot Inspect();
    AccessibleSpace CreateWorkspaceSpace(string displayName, string? spaceId = null, bool isShared = false);
    ManagedUserRecord AddUser(string username, string password);
    ManagedDeviceRecord AssignDeviceOwner(string device, string username);
    IssuedGrantRecord ConfigureGrant(
        string subject,
        string uri,
        AccessMode mode,
        string subjectKind = "principal",
        bool isDeny = false
    );
    IssuedApiKeyRecord CreateApiKey(
        string displayName,
        AccessMode maxMode,
        string? scopedSpace = null,
        int? ttlHours = null
    );
    void RevokeApiKey(string keyId);
}
