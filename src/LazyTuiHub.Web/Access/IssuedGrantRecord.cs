namespace LazyTuiHub.Web.Access;

public sealed record IssuedGrantRecord(
    string Username,
    string Uri,
    bool CanRead,
    bool CanWrite,
    bool CanManage = false,
    bool IsDeny = false,
    string SubjectKind = "principal"
);
