namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryAssetRecord(
    string Id,
    string ItemId,
    int PageIndex,
    string Sha256,
    string Md5,
    int Width,
    int Height,
    string AspectBucket,
    string Format,
    long SizeBytes,
    string DominantColor,
    string Caption,
    DateTimeOffset? CapturedAt,
    IReadOnlyList<GalleryObservationRecord> Observations
);
