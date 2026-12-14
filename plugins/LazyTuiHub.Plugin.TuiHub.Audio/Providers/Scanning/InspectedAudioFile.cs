namespace LazyTuiHub.Plugin.TuiHub.Audio;

public sealed record InspectedAudioFile(
    string Title,
    string Artist,
    string Album,
    int DiscNumber,
    int TrackNumber,
    string Format,
    int BitrateKbps,
    int SampleRateHz,
    bool Lossless,
    long DurationMs,
    string ReleaseYear,
    string? EmbeddedCoverPath,
    IReadOnlyDictionary<string, string>? AdditionalFields = null
);
