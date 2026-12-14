using LazyTuiHub.Interaction;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed class AudioOperations(AudioStore store)
{
    [Capability("Search an active audio metadata catalog provider (for example Bangumi or MusicBrainz).")]
    public Task<AudioCatalogMetadata[]> SearchCatalog(string provider, string query, CancellationToken token) =>
        store.SearchCatalogAsync(provider, query, token);

    [Capability("Import and link a catalog entry to an audio work.")]
    public Task<AudioWorkRecord> LinkCatalog(
        string work,
        string provider,
        string externalId,
        CancellationToken token
    ) => store.LinkCatalogAsync(work, provider, externalId, token);

    [Capability("Remove a linked catalog entry from an audio work.")]
    public AudioWorkRecord UnlinkCatalog(string work, string provider, string? externalId = null) =>
        store.UnlinkCatalog(work, provider, externalId);

    [Capability("Automatically match and fill audio work metadata from probes, accounts, or release codes.")]
    public async Task<AudioWorkRecord> Fill(string work, CancellationToken token) =>
        (await store.FillWorkAsync(work, token)).Work;

    [Capability("Connect an online audio account provider and sync its collection.")]
    public async Task<AudioOriginRecord> Connect(string provider, string secret, CancellationToken token) =>
        (await store.ConnectAccountAsync(provider, secret, token)).Connection;

    [Capability("Synchronize a connected audio folder or online account.")]
    public async Task<AudioOriginRecord> Sync(string connection, CancellationToken token) =>
        (await store.SyncConnectionAsync(connection, token)).Connection;

    [Capability("Disconnect an online audio account while keeping synced works.")]
    public AudioOriginRecord Disconnect(string connection) => store.DisconnectConnection(connection);

    [Capability("Create or update an audio playlist.")]
    public AudioPlaylistRecord SavePlaylist(
        string name,
        string[] trackIds,
        string? playlistId = null,
        string? description = null
    ) => store.SavePlaylist(playlistId, name, description, trackIds);

    [Capability("Remove an audio playlist.")]
    public void RemovePlaylist(string playlist) => store.RemovePlaylist(playlist);

    [Capability("Show complete details, variants, tracks, observations, and playback progress for an audio work.")]
    public AudioWorkRecord Show(string work) => store.InspectWork(work);

    [Capability(
        "Edit title, category, release code, circle, composer, favorite flag, rating, or notes for an audio work."
    )]
    public AudioWorkRecord Edit(
        string work,
        string? title = null,
        string? category = null,
        string? releaseCode = null,
        string? circle = null,
        string? composer = null,
        bool? favorite = null,
        int? rating = null,
        string? notes = null
    ) =>
        store.EditWork(
            work,
            title: title,
            category: category,
            releaseCode: releaseCode,
            circle: circle,
            composer: composer,
            favorite: favorite,
            rating: rating,
            notes: notes
        );

    [Capability(
        "Query audio works by text, scope (all, continue, local, online, needs-match, favorites), category, circle, voice actor, tag, origin, or playlist."
    )]
    public IReadOnlyList<AudioWorkRecord> List(
        string query = "",
        string scope = "all",
        string? category = null,
        string? circle = null,
        string? voiceActor = null,
        string? tag = null,
        string? originId = null,
        string? playlistId = null,
        string? gameId = null,
        string sort = "recent"
    ) =>
        store.QueryWorks(
            new AudioQueryFilter(query, scope, category, circle, voiceActor, tag, originId, playlistId, gameId, sort)
        );

    [Capability("Scan or rescan a local folder for audio works, nested variants, CUE sheets, and scripts.")]
    public Task<AudioScanSummary> Scan(
        string root,
        CancellationToken token,
        string scanner = AudioWorkScanner.DiscoverScanner,
        string? label = null
    ) => store.ScanOriginAsync(scanner, root, label, token);

    [Capability("Remove a scanned audio folder origin or connection while keeping curated work metadata.")]
    public void RemoveOrigin(string origin) => store.RemoveOrigin(origin);

    [Capability("Inspect audio library permissions, scanners, connections, catalogs, playlists, and filter facets.")]
    public AudioInspection Inspect() => store.InspectLibrary();
}
