namespace LazyTuiHub.Interaction;

public sealed record WorkspaceIdentity(
    string Username,
    string Account,
    DateTimeOffset Expires,
    IReadOnlyList<WorkspaceGrant> Grants,
    bool OwnsAccount = true
);
