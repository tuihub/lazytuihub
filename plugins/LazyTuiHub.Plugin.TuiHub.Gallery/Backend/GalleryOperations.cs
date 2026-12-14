using LazyTuiHub.Interaction;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed class GalleryOperations(GalleryStore store)
{
    [Capability("Inspect gallery permissions, scanners, connections, catalogs, scope counts, and filter facets.")]
    public GalleryInspection Inspect() => store.Inspect();

    [Capability(
        "Query gallery items by text, scope (all, local, online, sets, needs-match, favorites), category, creator, tag, aspect bucket, game, or origin."
    )]
    public IReadOnlyList<GalleryItemRecord> List(
        string query = "",
        string scope = "all",
        string? category = null,
        string? creator = null,
        string? tag = null,
        string? aspectBucket = null,
        string? gameId = null,
        string? originId = null,
        string sort = "recent"
    ) =>
        store.Query(new GalleryQueryFilter(query, scope, category, creator, tag, aspectBucket, gameId, originId, sort));

    [Capability("Show complete details, ordered pages, catalog links, and observations for one gallery item.")]
    public GalleryItemRecord Show(string item) => store.InspectItem(item);

    [Capability("Scan or rescan a local image folder using an active gallery scanner.")]
    public Task<GalleryScanSummary> Scan(
        string root,
        CancellationToken token,
        string scanner = GalleryScanner.DiscoverScanner,
        string? label = null
    ) => store.ScanOriginAsync(scanner, root, label, token);

    [Capability("Connect an online gallery account provider and sync its items.")]
    public async Task<GalleryOriginRecord> Connect(string provider, string secret, CancellationToken token) =>
        (await store.ConnectAccountAsync(provider, secret, token)).Connection;

    [Capability("Synchronize a connected gallery folder or online account.")]
    public async Task<GalleryOriginRecord> Sync(string connection, CancellationToken token) =>
        (await store.SyncConnectionAsync(connection, token)).Connection;

    [Capability("Disconnect a gallery account connection while retaining synced items.")]
    public GalleryOriginRecord Disconnect(string connection) => store.DisconnectConnection(connection);

    [Capability("Remove a scanned folder origin or connection while keeping curated gallery metadata.")]
    public void RemoveOrigin(string origin) => store.RemoveOrigin(origin);

    [Capability("Search an active gallery catalog provider by tags, query, or md5:<hash>.")]
    public Task<GalleryCatalogMetadata[]> SearchCatalog(string provider, string query, CancellationToken token) =>
        store.SearchCatalogAsync(provider, query, token);

    [Capability("Link a gallery catalog record to an existing gallery item.")]
    public Task<GalleryItemRecord> LinkCatalog(
        string item,
        string provider,
        string externalId,
        CancellationToken token
    ) => store.LinkCatalogAsync(item, provider, externalId, token);

    [Capability("Unlink a gallery catalog record from a gallery item.")]
    public GalleryItemRecord UnlinkCatalog(string item, string provider) => store.UnlinkCatalog(item, provider);

    [Capability("Automatically match and fill catalog metadata using probe anchors or page MD5 hashes.")]
    public async Task<GalleryItemRecord> Fill(string item, CancellationToken token) =>
        (await store.FillItemAsync(item, token)).Item;

    [Capability("Edit title, category, creator, source URI, tags, favorite flag, rating, or notes for a gallery item.")]
    public GalleryItemRecord Edit(
        string item,
        string? title = null,
        string? category = null,
        string? creator = null,
        string? sourceUri = null,
        bool? favorite = null,
        int? rating = null,
        string? notes = null
    ) =>
        store.EditItem(
            item,
            title: title,
            category: category,
            creator: creator,
            sourceUri: sourceUri,
            updateFavorite: favorite.HasValue,
            favorite: favorite ?? false,
            updateRating: rating.HasValue,
            rating: rating ?? 0,
            updateNotes: notes is not null,
            notes: notes
        );

    [Capability("Merge multiple gallery item IDs into one multi-page artwork set.")]
    public GalleryItemRecord Group(string[] items, string? title = null) => store.GroupItems(items, title);

    [Capability("Split a multi-page artwork set into individual single-image items.")]
    public IReadOnlyList<GalleryItemRecord> Split(string item) => store.SplitItem(item);
}
