using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class GameCuration(
    GameLibrary library,
    IWorkflowExecutor workflows,
    GameIdIndex index,
    IEnumerable<SqliteGameProvider> offline,
    IEnumerable<IGameNewsProvider> newsProviders
)
{
    private ProviderOperations Provider(string name) => new(name, workflows);

    public Task<GameMetadata[]> SearchAsync(string provider, string query, CancellationToken token) =>
        Provider(provider).Search(query, token);

    public Task<GameEntry> LinkAsync(string? game, CatalogKey source, CancellationToken token) =>
        Provider(source.Provider).Import(source.Id, token, game);

    public async Task<CatalogKey[]> CandidatesAsync(string game, CancellationToken token)
    {
        var direct = Anchors(library.Show(game));
        return await Task.Run(
            () =>
                direct
                    .SelectMany(key => index.Match(key).Candidates)
                    .Distinct()
                    .OrderBy(key => key.Provider, StringComparer.Ordinal)
                    .ThenBy(key => key.Id, StringComparer.Ordinal)
                    .ToArray(),
            token
        );
    }

    public async Task<int> FillAsync(string game, CancellationToken token)
    {
        var detail = library.Show(game);
        var available = offline.Select(c => c.AvailableCatalog).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var keys = await Task.Run(
            () =>
                Anchors(detail)
                    .SelectMany(key =>
                    {
                        var match = index.Match(key);
                        return match.Unique ? match.Candidates : [key];
                    })
                    .Distinct()
                    .Where(key => available.Contains(key.Provider))
                    .ToArray(),
            token
        );
        var count = 0;
        foreach (var group in keys.GroupBy(key => key.Provider, StringComparer.Ordinal))
        {
            if (
                group.Count() != 1
                || detail.Sources.Any(source => source.Provider.Equals(group.Key, StringComparison.Ordinal))
            )
                continue;
            await LinkAsync(game, group.Single(), token);
            count++;
        }
        return count;
    }

    public bool HasNews(GameDetails detail) => NewsTargets(detail).Any();

    public bool HasNews(GameOrigin origin) =>
        origin.LastSync is not null
        && (
            HasNewsProvider(origin.Provider)
            || origin.Provider is "discover"
                && library.SourceTitles(origin.Id).Keys.Any(key => HasNewsProvider(key.Provider))
        );

    public async Task<IReadOnlyList<string>> FollowNewsAsync(string game, CancellationToken token)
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

    public async Task<int> FollowLibraryNewsAsync(string connection, CancellationToken token, bool refresh = true)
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

    private IEnumerable<(IGameNewsProvider Provider, CatalogKey Key)> NewsTargets(GameDetails detail) =>
        from key in detail
            .Availability.Select(a => new CatalogKey(a.Provider, a.SourceId))
            .Concat(detail.Sources.Select(s => new CatalogKey(s.Provider, s.ExternalId)))
            .Distinct()
        from provider in newsProviders
        where provider.Available && provider.Id.Equals(key.Provider, StringComparison.Ordinal)
        select (provider, key);

    private bool HasNewsProvider(string provider) =>
        newsProviders.Any(p => p.Available && p.Id.Equals(provider, StringComparison.Ordinal));

    private static CatalogKey[] Anchors(GameDetails detail) =>
        detail
            .Availability.Select(item => new CatalogKey(item.Provider, item.SourceId))
            .Concat(detail.Sources.Select(item => new CatalogKey(item.Provider, item.ExternalId)))
            .Where(key => key.Provider is not ("folder" or "discover"))
            .Distinct()
            .ToArray();
}
