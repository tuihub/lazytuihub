namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed record AudioScanSummary(
    AudioOriginRecord Origin,
    int WorksAffected,
    int TracksIndexed,
    IReadOnlyList<string> UnreadablePaths
);
