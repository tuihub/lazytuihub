namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public interface IGallerySourceProbe
{
    int Order => 0;

    GalleryObservationHint? Inspect(string scanRoot, FileInfo file);
}
