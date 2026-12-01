using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GameWorkspace(GameOperations games) : IWorkspacePage, IWorkspaceLookup, IWorkspaceSettings
{
    public IWorkspacePage Settings => new GameSourceSettings(games);
    private const string Add = "add";
    private const string Edit = "edit";
    private const string Scope = "scope";
    private const string TitleLabel = "Title";
    private const string Title = "title";
    private const string Category = "category";
    private const string Provider = "provider";
    private const string Query = "query";
    private const string Candidate = "candidate";
    private const string Identify = "identify";
    private const string Move = "move";
    private const string Split = "split";
    private static readonly UiChoice[] Views =
    [
        new("All", "All Games", "square.grid.2x2"),
        new("Installed", "Installed", "internaldrive"),
        new("Online", "Online", "cloud"),
        new("Needs match", "Needs Match", "questionmark.square.dashed"),
    ];
    public IReadOnlyList<UiFilter> Navigation => [new(Scope, "Games", Views, true)];
    public bool SearchesCollection => true;

    public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var scope = query.Filter(Scope);
        var source = scope.StartsWith("source/", StringComparison.Ordinal) ? scope["source/".Length..] : null;
        var all = games.Shelf();
        var inventory = source is null ? all : games.Shelf(connection: source);
        var sort = query.Filter("sort");
        var rows = GameOperations
            .FilterShelf(
                inventory,
                query.Text,
                Value(Category),
                Value(Provider),
                source is not null || scope.Length == 0 ? "All" : scope,
                sort.Length == 0 ? TitleLabel : sort
            )
            .ToArray();
        var choices = Views.Select(c =>
            c with
            {
                Count = c.Id switch
                {
                    "Installed" => all.Count(g => g.Installations > 0),
                    "Online" => all.Count(g => g.Accounts > 0),
                    "Needs match" => all.Count(g => g.NeedsMatch),
                    _ => all.Count,
                },
            }
        );
        if (games.CanViewSources)
            choices = choices.Concat(
                games
                    .Connections()
                    .Select(s => new UiChoice(
                        "source/" + s.Id,
                        s.CurrentDevicePath is { } folder
                            ? Path.GetFileName(folder) + " · " + GameSourceSettings.ScannerTitle(s.Provider)
                            : s.Label,
                        s.Local ? "folder" : "person.crop.circle"
                    ))
            );
        return Task.FromResult(
            new UiPageContent(
                rows.Select(g => new UiItem(
                        g.Id,
                        g.Title,
                        g.Summary,
                        Shelf: new(
                            g.Cover,
                            string.Join(", ", g.Providers),
                            g.TotalMinutes,
                            g.LastPlayed,
                            g.Released,
                            g.Aliases,
                            g.Categories.Select(c => new UiChoice(c, c)).ToArray(),
                            g.Detection,
                            g.NeedsMatch
                        )
                    ))
                    .ToArray(),
                all.Count == 0
                    ? "Connect a game account or scan a folder to build your library."
                    : "No games in this view.",
                games.CanAdd ? [new(Add, "Add Game", [new(Title, TitleLabel)], Icon: "ActionIconAdd")] : [],
                [
                    new(Scope, "Games", choices.ToArray(), true),
                    Filter(Category, "Category", all.SelectMany(g => g.Categories)),
                    Filter(Provider, "Provider", all.SelectMany(g => g.Providers)),
                    new(
                        "sort",
                        "Sort",
                        [
                            new(TitleLabel, TitleLabel),
                            new("Recently played", "Last played"),
                            new("Most played", "Playtime"),
                        ]
                    ),
                ],
                Presentation: "shelf",
                SettingsLinks: SourceLinks(),
                Total: rows.Length
            )
        );
        string? Value(string key) => query.Filter(key) is { Length: > 0 } value ? value : null;
    }

    private UiChoice[] SourceLinks()
    {
        if (!games.CanManageSources)
            return [];
        List<UiChoice> links = [];
        if (games.Platforms.Count > 0)
            links.Add(new("", "Connect an Account…", "person.crop.circle"));
        if (games.InstallationScanners.Any(s => s.Id is "discover"))
            links.Add(new("scan/discover", "Add Local Scan Folder…", "folder"));
        return links.ToArray();
    }

    private static UiFilter Filter(string id, string title, IEnumerable<string> values) =>
        new(
            id,
            title,
            [
                new("", "All"),
                .. values
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.CurrentCultureIgnoreCase)
                    .Select(v => new UiChoice(v, v)),
            ]
        );

    public async Task<UiDetail> InspectAsync(string item, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var game = games.Show(item);
        var edit = games.CanEdit(item);
        List<UiAction> actions = [];
        if (edit)
        {
            actions.Add(new(Edit, "Edit Metadata", EditFields(game), Role: "edit"));
            var providers = games.Platforms.Select(p => new UiChoice(p.Id, p.Id)).ToArray();
            if (providers.Length > 0)
                actions.Add(
                    new(
                        Identify,
                        "Identify",
                        [
                            new(Provider, "Catalog", Value: providers[0].Id, Choices: providers),
                            new(Query, "Search", Value: game.Entry.Title),
                            new(Candidate, "Matches", Kind: "lookup"),
                        ]
                    )
                );
            if (providers.Length > 0)
                actions.Add(new("fill", "Auto-fill"));
            if (games.HasNews(game))
                actions.Add(new("news", "Follow News"));
        }
        var catalogs = game
            .Sources.Select(s => new UiRecord(
                Key(item, s.Provider, s.ExternalId),
                s.Title,
                $"{s.Provider} · {s.ExternalId}",
                edit
                    ?
                    [
                        new("refresh-link", "Refresh"),
                        new("unlink", "Unlink", DataLossNotice: "Remove this catalog link from the game?"),
                    ]
                    : []
            ))
            .ToArray();
        var metadata = game.Fields;
        var fields = metadata
            .Where(field => field.Name is not ("Description" or "Cover"))
            .Select(f => new UiRecord(f.Name, f.Name, f.Value, Attribution: f.Source))
            .ToArray();
        var description = metadata.FirstOrDefault(field => field.Name is "Description");
        var mappings = (await games.MappingsAsync(game, token))
            .Select(match =>
            {
                var ids = string.Join(" ↔ ", match.Keys.Select(key => $"{key.Provider} {key.Id}"));
                return new UiRecord(
                    ids,
                    match.Unique ? "Unique dataset match" : "Possible catalog matches",
                    ids,
                    Icon: "link",
                    Status: match.Unique ? "confirmed" : "possible"
                );
            })
            .DistinctBy(record => record.Id, StringComparer.Ordinal)
            .ToArray();
        return new UiDetail(
            game.Entry.Title,
            description?.Value ?? string.Empty,
            actions,
            Sections:
            [
                new("Installations & accounts", Inventory(game, edit)),
                new("Cross-catalog matches", mappings),
                new("Linked catalogs", catalogs),
                new("Metadata", fields),
            ],
            Inspector: new UiInspector(
                new UiActionGroup(
                    actions.Find(action => action.Id is Edit),
                    actions.Find(action => action.Id is Identify),
                    actions.Where(action => action.Id is not (Edit or Identify)).ToArray()
                )
            )
        );
    }

    private static UiRecord[] Inventory(GameDetails game, bool edit) =>
        game
            .Availability.Select(a => new UiRecord(
                Key(game.Entry.Id, a.Origin, a.Evidence),
                a.Location is null ? a.Provider + " · " + a.Label : a.Label + " · " + Path.GetFileName(a.Location),
                string.Join(
                    "\n",
                    new[]
                    {
                        a.Location ?? (a.Provider + " · " + a.SourceId),
                        a.Status,
                        a.Installation?.Engine,
                        a.Installation is { } e ? string.Join(", ", e.Signals) : null,
                        a.Activity?.TotalMinutes is { } minutes ? $"{minutes} min played" : null,
                        a.Activity is { PlatformMinutes.Count: > 0 } activity
                            ? string.Join(
                                " · ",
                                activity.PlatformMinutes.Select(pair => $"{pair.Key} {pair.Value} min")
                            )
                            : null,
                    }.Where(s => !string.IsNullOrEmpty(s))
                ),
                edit
                    ?
                    [
                        new(Move, "Reassign", [new(Query, "Search games"), new(Candidate, "Game", Kind: "lookup")]),
                        new(Split, "Split into New Game", [new(Title, TitleLabel, Value: game.Entry.Title)]),
                    ]
                    : [],
                Icon: a.Location is null ? "cloud" : "internaldrive"
            ))
            .ToArray();
}
