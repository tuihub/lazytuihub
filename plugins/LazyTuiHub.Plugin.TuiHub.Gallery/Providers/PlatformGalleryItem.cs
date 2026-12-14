namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public sealed record PlatformGalleryItem(
    string ExternalId,
    string Title,
    string Status = "Saved",
    string? Creator = null,
    string? Category = null,
    string? SourceUri = null,
    IReadOnlyList<string>? Tags = null,
    string? ContentMd5 = null,
    DateTimeOffset? CapturedAt = null
);
