namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed record AudioWorkObservationRecord(
    string ConnectionId,
    bool Local,
    string Provider,
    string ExternalId,
    string RootPath,
    string Status,
    string Label,
    bool Present
);
