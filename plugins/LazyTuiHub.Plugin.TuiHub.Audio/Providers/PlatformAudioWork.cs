namespace LazyTuiHub.Plugin.TuiHub.Audio;

public sealed record PlatformAudioWork(
    string ExternalId,
    string Title,
    string Status = "Collected",
    string? AltTitle = null,
    string? Category = null,
    string? ReleaseCode = null,
    string? Circle = null,
    string? Composer = null,
    string? ReleaseDate = null,
    string? SourceUri = null,
    IReadOnlyList<string>? Tags = null
);
