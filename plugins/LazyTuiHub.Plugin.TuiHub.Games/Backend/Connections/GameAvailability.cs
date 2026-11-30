namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record GameAvailability(
    string Origin,
    string Evidence,
    string Provider,
    string Label,
    string SourceId,
    string Status,
    string? Location,
    GameActivity? Activity = null,
    InstallationEvidence? Installation = null
);
