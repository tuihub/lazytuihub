namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed record AudioInspection(
    bool CanEdit,
    bool CanManageOrigins,
    IReadOnlyList<AudioScannerSummary> Scanners,
    IReadOnlyList<AudioOriginRecord> Origins,
    IReadOnlyList<AudioAccountProviderSummary> AccountProviders,
    IReadOnlyList<AudioCatalogSummary> Catalogs,
    IReadOnlyList<AudioPlaylistRecord> Playlists,
    int AllCount,
    int ContinueListeningCount,
    int LocalCount,
    int OnlineCount,
    int NeedsMatchCount,
    int FavoriteCount,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> Circles,
    IReadOnlyList<string> VoiceActors,
    IReadOnlyList<string> Tags
);
