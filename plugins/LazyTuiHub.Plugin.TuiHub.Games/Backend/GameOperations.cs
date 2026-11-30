using System.Text.Json;
using LazyTuiHub.Interaction;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class GameOperations(
    GameLibrary library,
    GameConnections accounts,
    GameCuration curation,
    IEnumerable<IGameNewsProvider> newsProviders
)
{
    public bool CanAdd => library.CanAddGames;
    public bool CanViewSources => library.CanReadConnections;
    public bool CanManageSources => library.CanManageConnections;

    public bool CanEdit(string game) => library.CanEditGame(game);

    public IReadOnlyList<GameAccountProvider> Platforms => accounts.Providers;
    public IReadOnlyList<IInstallationScanner> InstallationScanners => accounts.Scanners;

    [Capability("List installed providers and installation scanners.")]
    public object Providers() =>
        new
        {
            Platforms = Platforms.Select(p => new { p.Id, p.UsesToken }),
            Scanners = InstallationScanners.Select(s => s.Id),
        };

    [Capability("List game entries.")]
    public IReadOnlyList<GameEntry> List() => library.List();

    [Capability(
        "Browse the library by title, alias, category, provider or scope (All, Installed, Online, Needs match). Sort by Title, Recently played or Most played."
    )]
    public IReadOnlyList<GameShelfItem> Shelf(
        string query = "",
        string? category = null,
        string? provider = null,
        string scope = "All",
        string sort = "Title",
        string? connection = null
    ) => FilterShelf(library.Shelf(connection), query, category, provider, scope, sort).ToArray();

    public static IEnumerable<GameShelfItem> FilterShelf(
        IEnumerable<GameShelfItem> shelf,
        string query,
        string? category,
        string? provider,
        string scope,
        string sort = "Title"
    )
    {
        var matches = shelf.Where(i =>
            (
                i.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                || i.Aliases.Any(a => a.Contains(query, StringComparison.OrdinalIgnoreCase))
            )
            && (category is null || i.Categories.Contains(category, StringComparer.Ordinal))
            && (provider is null || i.Providers.Contains(provider, StringComparer.Ordinal))
            && InScope(i, scope)
        );

        return sort switch
        {
            "Title" => matches,
            "Recently played" => matches.OrderByDescending(i => i.LastPlayed),
            "Most played" => matches.OrderByDescending(i => i.TotalMinutes),
            _ => throw new ArgumentException($"Unknown library sort '{sort}'.", nameof(sort)),
        };
    }

    private static bool InScope(GameShelfItem i, string scope) =>
        scope switch
        {
            "Installed" => i.Installations > 0,
            "Online" => i.Accounts > 0,
            "Needs match" => i.NeedsMatch,
            "All" => true,
            _ => throw new ArgumentException($"Unknown shelf scope '{scope}'.", nameof(scope)),
        };

    [Capability("Inspect account and folder connections.")]
    public IReadOnlyList<GameOrigin> Connections() => library.Origins();

    [Capability("Connect a platform account. Token-based providers prompt for a personal token.")]
    public async Task<GameOrigin> Bind(
        string provider,
        SecretInput personalToken,
        InteractionOutput output,
        CancellationToken token
    )
    {
        var platform = Platforms.FirstOrDefault(p => p.Id.Equals(provider, StringComparison.Ordinal))
            ?? throw new ArgumentException($"Unknown provider '{provider}'.", nameof(provider));
        var origin = await accounts.BindAsync(
            provider,
            platform.UsesToken ? personalToken.Read() : string.Empty,
            uri => output.Notify(uri.AbsoluteUri),
            token
        );
        if (!platform.SyncOnConnect)
            return origin;
        try
        {
            await accounts.SyncAsync(origin.Id, token);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            throw new InvalidOperationException(
                $"Account {origin.ExternalId} connected. Library sync failed: {error.Message} Retry Sync for {origin.Id}.",
                error
            );
        }
        return library.Origins().Single(item => item.Id.Equals(origin.Id, StringComparison.Ordinal));
    }

    [Capability("Synchronize a connected account.")]
    public Task<int> Sync(string connection, CancellationToken token) => accounts.SyncAsync(connection, token);

    [Capability("Disconnect a source and keep its library snapshot.")]
    public void Disconnect(string connection) => library.Disconnect(connection);

    [Capability("Discover game installations recursively, import an organized folder, or scan a Steam library.")]
    public Task<ScanSummary> Scan(string scanner, string root, CancellationToken token) =>
        accounts.ScanAsync(scanner, root, token);

    [Capability("Fill missing metadata from installed catalogs.")]
    public Task<int> Fill(string game, CancellationToken token) => curation.FillAsync(game, token);

    [Capability("Find metadata candidates for a game.")]
    public Task<CatalogKey[]> Candidates(string game, CancellationToken token) => curation.CandidatesAsync(game, token);

    internal Task<(CatalogKey[] Keys, bool Unique)[]> MappingsAsync(GameDetails game, CancellationToken token) =>
        curation.MappingsAsync(game, token);

    [Capability("Search a provider catalog by title.")]
    public Task<GameMetadata[]> Search(string provider, string query, CancellationToken token) =>
        curation.SearchAsync(provider, query, token);

    [Capability("Look up one catalog entry by its external ID.")]
    public Task<GameMetadata> Lookup(string provider, string sourceId, CancellationToken token) =>
        curation.LookupAsync(new(provider, sourceId), token);

    [Capability("Link or refresh a catalog entry.")]
    public Task Link(string game, string provider, string sourceId, CancellationToken token) =>
        curation.LinkAsync(game, new(provider, sourceId), token);

    [Capability("Remove a linked catalog entry.")]
    public void Unlink(string game, string provider, string sourceId) => library.Unlink(game, provider, sourceId);

    [Capability("Override a metadata field. Omit value to restore the source.")]
    public void SetField(string game, string field, string? value = null) => library.SetField(game, field, value);

    [Capability("Move a source observation to an existing game.")]
    public void Assign(string connection, string evidence, string game) => library.Assign(connection, evidence, game);

    [Capability("Move a source observation to a new game.")]
    public GameEntry Split(string connection, string evidence, string title) =>
        library.Split(connection, evidence, title);

    private IEnumerable<(IGameNewsProvider Provider, CatalogKey Key)> NewsTargets(GameDetails detail) =>
        from key in detail
            .Availability.Select(a => new CatalogKey(a.Provider, a.SourceId))
            .Concat(detail.Sources.Select(s => new CatalogKey(s.Provider, s.ExternalId)))
            .Distinct()
        from provider in newsProviders
        where provider.Available && provider.Id.Equals(key.Provider, StringComparison.Ordinal)
        select (provider, key);

    public bool HasNews(GameDetails detail) => NewsTargets(detail).Any();

    public bool HasNews(GameOrigin origin) =>
        origin.LastSync is not null
        && (
            HasNewsProvider(origin.Provider)
            || origin.Provider is "discover"
                && library.SourceTitles(origin.Id).Keys.Any(key => HasNewsProvider(key.Provider))
        );

    private bool HasNewsProvider(string provider) =>
        newsProviders.Any(p => p.Available && p.Id.Equals(provider, StringComparison.Ordinal));

    [Capability("Follow this game's official news in Reader and refresh its articles.")]
    public async Task<IReadOnlyList<string>> FollowNews(string game, CancellationToken token)
    {
        var detail = library.Show(game);
        var targets = NewsTargets(detail).ToArray();
        if (targets.Length == 0)
            throw new InvalidOperationException(
                "No active news source for this game. Enable the provider, RSS and Articles."
            );
        var feeds = new List<string>();
        foreach (var (provider, key) in targets)
            feeds.Add(await provider.FollowAsync(key.Id, detail.Entry.Title, true, token));
        return feeds;
    }

    [Capability("Follow news for all currently visible games in a selected account or installation source.")]
    public async Task<int> FollowLibraryNews(string connection, CancellationToken token, bool refresh = true)
    {
        var origin = library.Origins().Single(o => o.Id.Equals(connection, StringComparison.Ordinal));
        var targets = library.SourceTitles(origin.Id);
        var count = 0;
        foreach (var (key, title) in targets)
        {
            var provider = newsProviders.FirstOrDefault(p =>
                p.Available && p.Id.Equals(key.Provider, StringComparison.Ordinal)
            );
            if (provider is null)
                continue;
            await provider.FollowAsync(key.Id, title, refresh, token);
            count++;
        }
        if (count == 0 && !HasNewsProvider(origin.Provider))
            throw new InvalidOperationException("No games from an active news provider in this source.");
        return count;
    }

    [Capability("Create a game.")]
    public GameEntry Add(string title) => library.Add(title);

    [Capability("Show game details, linked sources and sessions.")]
    public GameDetails Show(string game) => library.Show(game);

    [Capability("Change the title or add or remove a category.")]
    public GameEntry Edit(
        string game,
        string? title = null,
        string? addCategory = null,
        string? removeCategory = null
    ) => library.Edit(game, title, addCategory, removeCategory);

    [Capability("Save the title, categories (JSON array) and field overrides (JSON object) together.")]
    public void EditInfo(string game, string title, string[] categories, IReadOnlyDictionary<string, string?> fields) =>
        library.EditInfo(new(game, title, categories), fields);

    [Capability("Record a play session with an ISO start and a duration.")]
    public void LogSession(string game, string device, DateTimeOffset start, TimeSpan duration) =>
        library.LogSession(game, new(device, start, duration));

    [Capability("Find matching source IDs in the bundled game ID dataset.")]
    public static async Task<JsonElement[]> Matches(string provider, string sourceId, CancellationToken token)
    {
        await using var input = GameDatasets.OpenIdList();
        return await GameIdDataset.FindAsync(input, provider, sourceId, token);
    }
}
