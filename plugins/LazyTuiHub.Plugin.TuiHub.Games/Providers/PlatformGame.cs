namespace LazyTuiHub.Plugin.TuiHub.Games;

public sealed record PlatformGame(
    string Id,
    string Title,
    string Status,
    string? Path = null,
    GameActivity? Activity = null,
    InstallationEvidence? Installation = null
);
