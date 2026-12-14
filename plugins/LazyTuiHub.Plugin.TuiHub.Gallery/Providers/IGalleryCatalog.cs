namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public interface IGalleryCatalog
{
    string ProviderId { get; }
    string DisplayName { get; }
    bool IsAvailable => true;
    string StatusDetail => DisplayName;
    bool SupportsHashLookup => false;

    Task<GalleryCatalogMetadata[]> SearchAsync(string query, CancellationToken token);
    Task<GalleryCatalogMetadata> LookupAsync(string externalId, CancellationToken token);
}
