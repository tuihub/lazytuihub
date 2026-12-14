namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed record AudioProgressRecord(
    string WorkId,
    string TrackId,
    string VariantKey,
    long PositionMs,
    bool Completed,
    DateTimeOffset LastPlayedAt
);
