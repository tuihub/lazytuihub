namespace LazyTuiHub.Plugin.TuiHub.Audio;

public sealed record AudioCatalogMetadata(
    string ProviderId,
    string ExternalId,
    string Title,
    string SourceUri,
    string? AltTitle = null,
    string? Summary = null,
    string? ReleaseDate = null,
    string? Category = null,
    string? ReleaseCode = null,
    string? Circle = null,
    string? Composer = null,
    IReadOnlyList<string>? VoiceActors = null,
    IReadOnlyList<string>? Tags = null
);
