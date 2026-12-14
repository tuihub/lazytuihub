namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryOriginRecord(
    string Id,
    string Scanner,
    string RootPath,
    string Label,
    DateTimeOffset? LastSyncedAt,
    int AssetCount,
    bool Local = true,
    bool Connected = true,
    string ExternalId = ""
);
