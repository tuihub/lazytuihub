namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryObservationRecord(
    string OriginId,
    string AssetId,
    string Device,
    string Path,
    long FileSize,
    long MtimeUnix,
    bool Present,
    string Provider = "",
    string ExternalId = "",
    string Status = "local"
);
