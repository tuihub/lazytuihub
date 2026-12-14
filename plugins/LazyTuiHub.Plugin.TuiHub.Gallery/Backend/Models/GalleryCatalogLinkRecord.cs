namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryCatalogLinkRecord(
    string Provider,
    string ExternalId,
    string Title,
    string Creator,
    string Category,
    string SourceUri,
    string[] Tags,
    string Summary,
    DateTimeOffset? CapturedAt,
    DateTimeOffset ImportedAt
);
