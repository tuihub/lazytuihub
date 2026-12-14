namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public sealed record GalleryScannedPage(
    int PageIndex,
    FileInfo File,
    GalleryScannedImage Image,
    string Caption,
    DateTimeOffset? CapturedAt,
    string Provider,
    string ExternalId
);
