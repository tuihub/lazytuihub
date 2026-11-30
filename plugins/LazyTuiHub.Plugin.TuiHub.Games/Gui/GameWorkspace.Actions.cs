using System.Text.Json;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GameWorkspace
{
    private static readonly string[] Metadata =
    [
        "Other title",
        "Released",
        "Developers",
        "Publishers",
        "Description",
        "Cover",
    ];

    private sealed record RecordKey(string Game, string Origin, string Source);

    private static string Key(string game, string origin, string source) =>
        JsonSerializer.Serialize(new RecordKey(game, origin, source));

    private static RecordKey ParseRecord(string item) =>
        JsonSerializer.Deserialize<RecordKey>(item) ?? throw new ArgumentException("Missing record.", nameof(item));

    private static List<UiField> EditFields(GameDetails game)
    {
        var upstream = (
            game with
            {
                Overrides = new Dictionary<string, string>(StringComparer.Ordinal),
            }
        ).Fields.ToDictionary(f => f.Name, f => f, StringComparer.Ordinal);
        UiField Override(string name) =>
            new(
                name,
                name,
                Value: game.Overrides.GetValueOrDefault(name),
                Kind: name is "Description" ? "multiline" : "override",
                SourceValue: upstream.GetValueOrDefault(name)?.Value ?? "",
                SourceLabel: upstream.GetValueOrDefault(name)?.Source
            );
        return
        [
            new(Title, "Title", Value: game.Entry.Title),
            Override("Other title"),
            new(Category, "Categories", Value: string.Join(", ", game.Entry.Categories), Kind: "tags"),
            .. Metadata.Where(n => n is not "Other title").Select(Override),
        ];
    }

    public async Task<IReadOnlyList<UiItem>> LookupAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        var query = fields.GetValueOrDefault(Query) ?? "";
        if (action is Move)
            return games
                .Shelf(query)
                .Where(g => !g.Id.Equals(ParseRecord(item).Game, StringComparison.Ordinal))
                .Select(g => new UiItem(g.Id, g.Title, g.Summary))
                .ToArray();
        var provider = fields[Provider];
        var hits = (await games.Search(provider, query, token)).ToList();
        var inferred = new HashSet<string>(StringComparer.Ordinal);
        if (string.Equals(query, games.Show(item).Entry.Title, StringComparison.Ordinal))
        {
            foreach (
                var key in (await games.Candidates(item, token))
                    .Where(k => k.Provider.Equals(provider, StringComparison.Ordinal))
                    .Select(k => k.Id)
            )
            {
                inferred.Add(key);
                if (hits.Any(h => h.ExternalId.Equals(key, StringComparison.Ordinal)))
                    continue;
                try
                {
                    hits.Add(await games.Lookup(provider, key, token));
                }
                catch (KeyNotFoundException)
                { /* This catalog snapshot has no entry for the cross-catalog ID. */
                }
            }
        }
        return hits.OrderByDescending(h => inferred.Contains(h.ExternalId))
            .Select(h => new UiItem(
                h.ExternalId,
                h.Title,
                string.Join(
                    " · ",
                    new[] { h.AlternativeTitle, h.ReleaseDate, string.Join(", ", h.Developers ?? []) }.Where(s =>
                        !string.IsNullOrEmpty(s)
                    )
                ),
                Shelf: new(h.ImageUrl, provider, null, null, h.ReleaseDate)
            ))
            .ToArray();
    }

    public async Task<UiActionResult> ExecuteAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        if (action is not Add)
            return new(await InvokeAsync(action, item, fields, token));
        token.ThrowIfCancellationRequested();
        var game = games.Add(fields[Title]);
        return new(
            $"Added {game.Title}.",
            new Dictionary<string, string>(StringComparer.Ordinal) { [Scope] = "All" },
            game.Id
        );
    }

    public async Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        switch (action)
        {
            case Add:
                return (await ExecuteAsync(action, item, fields, token)).Notice;
            case Edit:
                var changes = Metadata
                    .Where(fields.ContainsKey)
                    .ToDictionary(name => name, name => (string?)fields[name], StringComparer.Ordinal);
                games.EditInfo(
                    item,
                    fields[Title],
                    fields[Category].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
                    changes
                );
                return "Metadata saved.";
            case Identify:
                await games.Link(item, fields[Provider], fields[Candidate], token);
                return "Catalog entry linked.";
            case "fill":
                return $"Updated {await games.Fill(item, token)} metadata sources.";
            case "news":
                return $"Following {(await games.FollowNews(item, token)).Count} news feeds.";
            default:
                return await ChangeRecord(action, item, fields, token);
        }
    }

    private async Task<string> ChangeRecord(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        var key = ParseRecord(item);
        switch (action)
        {
            case Move:
                games.Assign(key.Origin, key.Source, fields[Candidate]);
                return "Record reassigned.";
            case Split:
                return $"Created {games.Split(key.Origin, key.Source, fields[Title]).Title}.";
            case "unlink":
                games.Unlink(key.Game, key.Origin, key.Source);
                return "Catalog entry unlinked.";
            case "refresh-link":
                await games.Link(key.Game, key.Origin, key.Source, token);
                return "Catalog entry refreshed.";
            default:
                throw new ArgumentException("Unknown library action.", nameof(action));
        }
    }
}
