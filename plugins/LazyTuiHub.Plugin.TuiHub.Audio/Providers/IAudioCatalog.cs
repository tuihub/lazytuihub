namespace LazyTuiHub.Plugin.TuiHub.Audio;

public interface IAudioCatalog
{
    string ProviderId { get; }
    string DisplayName { get; }
    bool IsAvailable { get; }
    string StatusDetail { get; }
    bool SupportsCodeLookup => false;

    Task<AudioCatalogMetadata[]> SearchAsync(string query, CancellationToken token);

    Task<AudioCatalogMetadata> LookupAsync(string externalId, CancellationToken token);
}
