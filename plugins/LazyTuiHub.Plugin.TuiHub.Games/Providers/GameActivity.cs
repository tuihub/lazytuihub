namespace LazyTuiHub.Plugin.TuiHub.Games;

public sealed record GameActivity(
    long? TotalMinutes,
    long? RecentMinutes,
    DateTimeOffset? LastPlayed,
    IReadOnlyDictionary<string, long> PlatformMinutes,
    string? IconUrl
);
