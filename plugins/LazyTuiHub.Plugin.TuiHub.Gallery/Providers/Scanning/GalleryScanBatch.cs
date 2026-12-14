namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public sealed record GalleryScanBatch(
    string RootPath,
    string ScannerId,
    IReadOnlyList<GalleryScannedGroup> Groups,
    int ScannedFiles,
    IReadOnlyList<string> UnreadablePaths
);
