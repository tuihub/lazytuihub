namespace LazyTuiHub.Plugin.TuiHub.Audio;

public sealed record AudioImportPayload(AudioCatalogMetadata Entry, string? WorkId = null);
