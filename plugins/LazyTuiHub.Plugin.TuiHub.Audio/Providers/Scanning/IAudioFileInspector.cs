namespace LazyTuiHub.Plugin.TuiHub.Audio;

public interface IAudioFileInspector
{
    InspectedAudioFile Inspect(FileInfo file, int fallbackDisc, int fallbackTrack);
}
