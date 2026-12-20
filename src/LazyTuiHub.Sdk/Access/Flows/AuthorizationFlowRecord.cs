namespace LazyTuiHub.Sdk;

public sealed record AuthorizationFlowRecord(
    string Id,
    AuthorizationFlowStatus Status,
    string ResourceUri,
    AccessMode Mode,
    bool IsDeny,
    string RequesterPrincipalId,
    string RequesterDisplayName,
    string TargetSubject,
    string SubjectKind,
    string? Reason,
    string? ResolutionNote,
    string? ExternalUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ResolvedAt,
    string? ResolvedBy
);
