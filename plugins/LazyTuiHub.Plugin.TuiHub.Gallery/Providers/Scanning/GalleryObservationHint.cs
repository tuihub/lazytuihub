namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public sealed record GalleryObservationHint(
    string? Provider = null,
    string? ExternalId = null,
    string? Category = null,
    string? Creator = null,
    IReadOnlyList<string>? Tags = null,
    string? SourceUri = null,
    string? GameId = null,
    string? GameTitle = null,
    string? GroupKey = null,
    string? GroupTitle = null,
    string? Caption = null,
    DateTimeOffset? CapturedAt = null
);
