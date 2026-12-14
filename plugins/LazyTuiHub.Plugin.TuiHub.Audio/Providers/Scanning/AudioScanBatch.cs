namespace LazyTuiHub.Plugin.TuiHub.Audio;

public sealed record AudioScanBatch(
    string RootPath,
    string ScannerId,
    IReadOnlyList<ScannedAudioWork> Works,
    IReadOnlyList<string> UnreadablePaths
);
