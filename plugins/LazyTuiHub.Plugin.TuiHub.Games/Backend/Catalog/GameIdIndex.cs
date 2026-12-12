using System.Globalization;
using System.Text.Json;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class GameIdIndex(Func<Stream> open)
{
    internal static GameIdIndex Bundled { get; } = new(GameDatasets.OpenIdList);
    private readonly Lazy<Dictionary<CatalogKey, List<CatalogKey[]>>> rows = new(() => Build(open));

    internal (CatalogKey[] Candidates, bool Unique) Match(CatalogKey key)
    {
        var normalized = NormalizeKey(key.Provider, key.Id);
        var index = rows.Value;
        if (!index.TryGetValue(normalized, out var found))
            return ([normalized], true);
        var candidates = found.SelectMany(row => row).Distinct().ToArray();
        return (
            candidates,
            found.Count == 1
                && candidates.Select(item => item.Provider).Distinct(StringComparer.Ordinal).Count()
                    == candidates.Length
                && candidates.All(item => index[item].Count == 1)
        );
    }

    internal CatalogKey[][] Rows(string provider, string sourceId) =>
        rows.Value.TryGetValue(NormalizeKey(provider, sourceId), out var found) ? found.ToArray() : [];

    internal static CatalogKey NormalizeKey(string provider, string id)
    {
        if (
            provider.Equals("vndb", StringComparison.Ordinal)
            && ulong.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out _)
        )
            id = "v" + id;
        return new(provider, id);
    }

    private static Dictionary<CatalogKey, List<CatalogKey[]>> Build(Func<Stream> open)
    {
        using var input = open();
        using var data = JsonDocument.Parse(input);
        var index = new Dictionary<CatalogKey, List<CatalogKey[]>>();
        foreach (var row in data.RootElement.GetProperty("entries").EnumerateArray())
        {
            var keys = RowKeys(row).Distinct().ToArray();
            foreach (var source in keys)
            {
                if (!index.TryGetValue(source, out var entries))
                    index[source] = entries = [];
                entries.Add(keys);
            }
        }
        return index;
    }

    private static IEnumerable<CatalogKey> RowKeys(JsonElement row)
    {
        foreach (var field in row.EnumerateObject())
        {
            if (field.Name is not ("steam" or "vndb" or "bangumi"))
                continue;
            var values =
                field.Value.ValueKind == JsonValueKind.Array ? field.Value.EnumerateArray().ToArray() : [field.Value];
            foreach (var value in values)
            {
                var id = value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString(),
                    JsonValueKind.Number => value.GetRawText(),
                    _ => null,
                };
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                yield return NormalizeKey(field.Name, id);
            }
        }
    }
}
