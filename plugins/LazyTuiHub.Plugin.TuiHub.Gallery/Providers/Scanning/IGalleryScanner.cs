namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public interface IGalleryScanner
{
    string Id { get; }
    string DisplayName { get; }
    string Description { get; }

    GalleryScanBatch Scan(
        string rootPath,
        IReadOnlyDictionary<string, GalleryCachedFile>? knownFiles,
        CancellationToken token
    );
}
