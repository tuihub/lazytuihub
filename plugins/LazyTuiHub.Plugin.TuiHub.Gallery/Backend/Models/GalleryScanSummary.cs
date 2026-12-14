namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryScanSummary(
    GalleryOriginRecord Origin,
    int ScannedFiles,
    int ItemsAffected,
    IReadOnlyList<string> UnreadablePaths
);
