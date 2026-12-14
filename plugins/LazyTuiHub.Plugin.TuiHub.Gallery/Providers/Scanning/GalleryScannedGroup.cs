namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public sealed record GalleryScannedGroup(
    string? GroupKey,
    string Category,
    string Title,
    string Creator,
    string SourceUri,
    string GameId,
    string GameTitle,
    string Provider,
    string ExternalId,
    IReadOnlyList<string> Tags,
    DateTimeOffset? CapturedAt,
    IReadOnlyList<GalleryScannedPage> Pages
);
