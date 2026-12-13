namespace LazyTuiHub.Web.Access;

public sealed record AccessManagementSnapshot(
    bool AccessEnabled,
    bool CanManageUsers,
    bool CanManageDevices,
    bool CanManageAccountGrants,
    IReadOnlyList<string> OwnedDevices,
    IReadOnlyList<ManagedUserRecord> Users,
    IReadOnlyList<ManagedDeviceRecord> Devices,
    IReadOnlyList<IssuedGrantRecord> IssuedGrants
);
