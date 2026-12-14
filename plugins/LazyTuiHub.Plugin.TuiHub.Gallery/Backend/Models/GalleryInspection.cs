namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryInspection(
    bool CanEdit,
    bool CanManageOrigins,
    IReadOnlyList<GalleryScannerSummary> Scanners,
    IReadOnlyList<GalleryOriginRecord> Origins,
    IReadOnlyList<GalleryAccountProviderSummary> AccountProviders,
    IReadOnlyList<GalleryCatalogSummary> Catalogs,
    int AllCount,
    int LocalCount,
    int OnlineCount,
    int SetCount,
    int NeedsMatchCount,
    int FavoriteCount,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> Creators,
    IReadOnlyList<string> Tags,
    IReadOnlyList<GalleryInspection.LinkedGameSummary> LinkedGames
)
{
    internal sealed record LinkedGameSummary(string GameId, string GameTitle, int ItemCount);
}
