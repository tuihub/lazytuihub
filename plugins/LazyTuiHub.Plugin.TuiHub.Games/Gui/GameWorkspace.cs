using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed class GameWorkspace(GameOperations games) : IWorkspacePage
{
    private const string Add = "add";
    private const string Edit = "edit";
    private const string Title = "title";
    private const string TitleLabel = "Title";

    public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var scope = query.Filter("scope");
        var sort = query.Filter("sort");
        var rows = games.Shelf(scope: scope.Length == 0 ? "All" : scope, sort: sort.Length == 0 ? TitleLabel : sort);
        return Task.FromResult(
            new UiPageContent(
                rows.Select(g => new UiItem(g.Id, g.Title, g.Summary)).ToArray(),
                "No games in this view.",
                games.CanAdd ? [new(Add, "Add Game", [new(Title, TitleLabel)], Icon: "ActionIconAdd")] : [],
                [
                    Choices("scope", "Library", "All", "Installed", "Online", "Needs match"),
                    Choices("sort", "Sort", TitleLabel, "Recently played", "Most played"),
                ]
            )
        );
    }

    public Task<UiDetail> InspectAsync(string item, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var game = games.Show(item);
        var text = string.Join(
            "\n\n",
            game.Entry.Categories.Concat(
                    game.Availability.Select(a =>
                        string.Join(" · ", new[] { a.Label, a.Status, a.Location }.Where(v => !string.IsNullOrEmpty(v)))
                    )
                )
                .Concat(game.Fields.Select(f => $"{f.Name}\n{f.Value}"))
        );
        return Task.FromResult(
            new UiDetail(
                game.Entry.Title,
                text,
                games.CanEdit(item) ? [new(Edit, "Edit Title", [new(Title, TitleLabel, Value: game.Entry.Title)])] : []
            )
        );
    }

    public Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        var game = action switch
        {
            Add => games.Add(fields[Title]),
            Edit => games.Edit(item, title: fields[Title]),
            _ => throw new ArgumentException("Unknown library action.", nameof(action)),
        };
        return Task.FromResult($"Saved {game.Title}.");
    }

    private static UiFilter Choices(string id, string title, params string[] choices) =>
        new(id, title, choices.Select(c => new UiChoice(c, c)).ToArray());
}
