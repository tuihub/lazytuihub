namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public sealed record GalleryCatalogMetadata(
    string ProviderId,
    string ExternalId,
    string Title,
    string SourceUri,
    string? Creator = null,
    string? Category = null,
    IReadOnlyList<string>? Tags = null,
    string? Summary = null,
    DateTimeOffset? CapturedAt = null,
    string? ContentMd5 = null
);
