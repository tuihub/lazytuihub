namespace LazyTuiHub.Plugin.TuiHub.Audio;

public interface IAudioWorkProbe
{
    public const int DefaultOrder = 100;

    int Order => DefaultOrder;

    AudioWorkHint? Inspect(
        string scanRoot,
        string workRoot,
        IReadOnlyList<FileInfo> audioFiles,
        IReadOnlyList<InspectedAudioFile> samples
    );
}
