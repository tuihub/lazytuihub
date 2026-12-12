namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record GameOrigin(
    string Id,
    string Provider,
    string ExternalId,
    string Label,
    bool Local,
    bool Connected,
    string? LastSync,
    long Revision
);
