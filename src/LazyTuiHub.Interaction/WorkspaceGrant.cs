namespace LazyTuiHub.Interaction;

public sealed record WorkspaceGrant(
    string Uri,
    bool CanRead,
    bool CanWrite,
    bool CanManage = false,
    bool IsDeny = false
);
