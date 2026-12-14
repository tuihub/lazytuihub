namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed record AudioQueryFilter(
    string Query = "",
    string Scope = "all",
    string? Category = null,
    string? Circle = null,
    string? VoiceActor = null,
    string? Tag = null,
    string? OriginId = null,
    string? PlaylistId = null,
    string? GameId = null,
    string Sort = "recent"
);
