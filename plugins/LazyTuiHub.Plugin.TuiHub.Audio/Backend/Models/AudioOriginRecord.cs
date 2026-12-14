namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed record AudioOriginRecord(
    string Id,
    string Scanner,
    string RootPath,
    string Label,
    DateTimeOffset? LastSyncedAt,
    int WorkCount,
    bool Local = true,
    bool Connected = true,
    string ExternalId = ""
);
