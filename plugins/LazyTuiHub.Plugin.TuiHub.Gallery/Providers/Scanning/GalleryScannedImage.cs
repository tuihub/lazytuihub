namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public sealed record GalleryScannedImage(
    string Sha256,
    string Md5,
    int Width,
    int Height,
    string AspectBucket,
    string Format,
    long SizeBytes,
    string DominantColor,
    byte[] SpatialPalette
);
