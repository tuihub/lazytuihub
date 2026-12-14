namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryCatalogSummary(
    string Id,
    string DisplayName,
    bool Available,
    bool SupportsHashLookup,
    string StatusText
);
