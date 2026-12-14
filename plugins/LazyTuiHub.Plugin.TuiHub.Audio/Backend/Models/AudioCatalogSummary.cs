namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed record AudioCatalogSummary(
    string ProviderId,
    string DisplayName,
    bool Available,
    bool SupportsCodeLookup,
    string Detail
);
