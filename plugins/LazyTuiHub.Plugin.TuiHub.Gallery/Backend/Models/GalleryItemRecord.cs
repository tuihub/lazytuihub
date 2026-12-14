namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryItemRecord(
    string Id,
    string Category,
    string Title,
    string Creator,
    string SourceUri,
    string GameId,
    string GameTitle,
    string ExternalHint,
    string[] Tags,
    bool Favorite,
    int Rating,
    string Notes,
    DateTimeOffset? CapturedAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<GalleryAssetRecord> Pages,
    int MatchedPageIndex = 0,
    bool HasLocal = false,
    bool HasOnline = false,
    bool NeedsMatch = true,
    IReadOnlyList<GalleryCatalogLinkRecord>? CatalogLinks = null,
    IReadOnlyList<GalleryAccountObservationRecord>? AccountObservations = null,
    IReadOnlyList<string>? OverriddenFields = null
);
