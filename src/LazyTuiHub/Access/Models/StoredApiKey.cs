using LazyTuiHub.Framework;

namespace LazyTuiHub.Access;

internal sealed record StoredApiKey(
    string Id,
    string Name,
    string PrincipalId,
    string PrincipalName,
    AccessMode MaxMode,
    string? ScopedSpace,
    long? ExpiresUnix,
    long CreatedAtUnix
);
