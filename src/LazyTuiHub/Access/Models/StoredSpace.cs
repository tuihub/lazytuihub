namespace LazyTuiHub.Access;

internal sealed record StoredSpace(string Id, string DisplayName, string? OwnerPrincipal, long CreatedAtUnix);
