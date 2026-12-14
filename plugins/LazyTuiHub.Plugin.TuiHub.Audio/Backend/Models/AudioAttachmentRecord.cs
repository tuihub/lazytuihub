namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed record AudioAttachmentRecord(
    string Id,
    string WorkId,
    string Kind,
    string Title,
    string Format,
    string TrackId,
    long SizeBytes,
    string FilePath
);
