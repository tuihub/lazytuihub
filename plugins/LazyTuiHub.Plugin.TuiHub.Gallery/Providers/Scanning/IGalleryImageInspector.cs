namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public interface IGalleryImageInspector
{
    GalleryScannedImage InspectOrReuse(FileInfo file, IReadOnlyDictionary<string, GalleryCachedFile>? knownFiles);
}
