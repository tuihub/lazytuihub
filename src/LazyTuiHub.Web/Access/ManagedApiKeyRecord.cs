namespace LazyTuiHub.Web.Access;

public sealed record ManagedApiKeyRecord(
    string KeyId,
    string DisplayName,
    string PrincipalName,
    string MaxMode,
    string ScopedSpace,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt
);
