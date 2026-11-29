using System.Text.Json;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class GameIdIndex(Func<Stream> open)
{
    internal static GameIdIndex Bundled { get; } = new(GameDatasets.OpenIdList);
    private readonly Lazy<Dictionary<CatalogKey, List<CatalogKey[]>>> rows = new(() => Build(open));

    internal (CatalogKey[] Candidates, bool Unique) Match(CatalogKey key)
    {
        var index = rows.Value;
        if (!index.TryGetValue(key, out var found))
            return ([key], true);
        var candidates = found.SelectMany(row => row).Distinct().ToArray();
        return (
            candidates,
            found.Count == 1
                && candidates.Select(item => item.Provider).Distinct(StringComparer.Ordinal).Count()
                    == candidates.Length
                && candidates.All(item => index[item].Count == 1)
        );
    }

    private static Dictionary<CatalogKey, List<CatalogKey[]>> Build(Func<Stream> open)
    {
        using var input = open();
        using var data = JsonDocument.Parse(input);
        var index = new Dictionary<CatalogKey, List<CatalogKey[]>>();
        foreach (var row in data.RootElement.GetProperty("entries").EnumerateArray())
        {
            var keys = GameCuration.RowKeys(row).Distinct().ToArray();
            foreach (var source in keys)
            {
                if (!index.TryGetValue(source, out var entries))
                    index[source] = entries = [];
                entries.Add(keys);
            }
        }
        return index;
    }
}
