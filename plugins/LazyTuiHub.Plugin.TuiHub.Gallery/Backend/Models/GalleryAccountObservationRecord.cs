namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryAccountObservationRecord(
    string ConnectionId,
    string Provider,
    string ExternalId,
    string Status,
    string Label,
    string SourceUri,
    bool Present
);
