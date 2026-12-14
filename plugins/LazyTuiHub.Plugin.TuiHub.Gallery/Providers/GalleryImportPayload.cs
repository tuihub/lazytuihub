namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public sealed record GalleryImportPayload(GalleryCatalogMetadata Metadata, string? TargetItemId = null);
