namespace LazyTuiHub.Plugin.TuiHub.Audio;

public interface IAudioScanner
{
    string Id { get; }
    string DisplayName { get; }
    string Description { get; }

    AudioScanBatch Scan(string rootPath, CancellationToken token);
}
