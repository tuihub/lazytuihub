namespace LazyTuiHub.Interaction;

public sealed record WorkspaceIdentity(
    string Username,
    string Space,
    DateTimeOffset? Expires,
    IReadOnlyList<WorkspaceGrant> Grants,
    bool ManagesSpace = true,
    string PrincipalId = "",
    string DisplayName = "",
    string AuthProviderId = "",
    string MaxMode = "all",
    bool CanCreateSpaces = false
);
