using LazyTuiHub.Sdk;

namespace LazyTuiHub.Web.Access;

public sealed record AccessManagementSnapshot(
    bool AccessEnabled,
    bool CanManageUsers,
    bool CanManageDevices,
    bool CanManageSpaceGrants,
    IReadOnlyList<string> OwnedDevices,
    IReadOnlyList<ManagedUserRecord> Users,
    IReadOnlyList<ManagedDeviceRecord> Devices,
    IReadOnlyList<IssuedGrantRecord> IssuedGrants,
    string PermissionProviderId = "local",
    bool SupportsDirectGrants = false,
    bool SupportsPasswordUsers = false,
    bool SupportsApiKeys = false,
    IReadOnlyList<AccessibleSpace>? Spaces = null,
    IReadOnlyList<ManagedApiKeyRecord>? ApiKeys = null
);
