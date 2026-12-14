namespace LazyTuiHub.Plugin.TuiHub.Audio;

public sealed record AudioWorkHint(
    string? Provider = null,
    string? ExternalId = null,
    string? Category = null,
    string? Title = null,
    string? AltTitle = null,
    string? ReleaseCode = null,
    string? Circle = null,
    string? Composer = null,
    string? ReleaseDate = null,
    string? GameId = null,
    string? GameTitle = null,
    IReadOnlyList<string>? VoiceActors = null,
    IReadOnlyList<string>? Tags = null,
    string? SourceUri = null
);
