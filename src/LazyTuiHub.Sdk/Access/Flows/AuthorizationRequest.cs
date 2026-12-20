namespace LazyTuiHub.Sdk;

public sealed record AuthorizationRequest(
    string ResourceUri,
    AccessMode Mode,
    string? TargetSubject = null,
    string SubjectKind = "principal",
    bool IsDeny = false,
    string? Reason = null,
    IReadOnlyDictionary<string, string>? Metadata = null
);
