namespace LazyTuiHub.Sdk;

public sealed record AccessibleSpace(
    string SpaceId,
    string DisplayName,
    bool IsDefault,
    bool CanManage,
    bool IsShared = false
);
