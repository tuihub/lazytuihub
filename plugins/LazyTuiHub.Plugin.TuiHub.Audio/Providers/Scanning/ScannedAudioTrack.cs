namespace LazyTuiHub.Plugin.TuiHub.Audio;

public sealed record ScannedAudioTrack(
    string VariantKey,
    int DiscNumber,
    int TrackNumber,
    string Title,
    string Artist,
    string Format,
    int BitrateKbps,
    int SampleRateHz,
    bool Lossless,
    long DurationMs,
    bool IsCueVirtual,
    long StartOffsetMs,
    long EndOffsetMs,
    string FilePath,
    string? MatchedScriptPath
);
