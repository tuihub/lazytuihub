namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryQueryFilter(
    string Query = "",
    string Scope = "all",
    string? Category = null,
    string? Creator = null,
    string? Tag = null,
    string? AspectBucket = null,
    string? GameId = null,
    string? OriginId = null,
    string Sort = "recent",
    string? ColorGrid = null
);
