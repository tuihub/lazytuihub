namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed record AudioPlaylistRecord(
    string Id,
    string Name,
    string Description,
    string[] TrackIds,
    DateTimeOffset UpdatedAt
);
