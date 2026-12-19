using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access;

internal sealed record StoredPrincipal(
    string Id,
    PrincipalKind Kind,
    string Name,
    string DisplayName,
    string DefaultSpace,
    long CreatedAtUnix
);
