namespace LazyTuiHub.Sdk;

public sealed record AuthorizationFlowQuery(
    AuthorizationFlowStatus? Status = null,
    string? ResourceUriPrefix = null,
    bool PendingForApprover = false,
    int Limit = 100
);
