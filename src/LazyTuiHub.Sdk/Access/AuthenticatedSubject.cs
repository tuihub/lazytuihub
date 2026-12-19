using LazyTuiHub.Framework;

namespace LazyTuiHub.Sdk;

public sealed record AuthenticatedSubject(
    string PrincipalId,
    string Username,
    string DisplayName,
    PrincipalKind Kind = PrincipalKind.User,
    AccessMode MaxMode = AccessMode.All,
    string? DefaultSpace = null,
    string? PinnedSpace = null,
    DateTimeOffset? ExpiresAt = null,
    IReadOnlySet<string>? Groups = null,
    IReadOnlyDictionary<string, string>? Attributes = null
);
