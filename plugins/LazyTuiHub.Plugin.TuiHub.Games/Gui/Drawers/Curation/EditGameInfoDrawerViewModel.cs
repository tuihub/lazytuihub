using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class EditGameInfoDrawerViewModel : GameDrawerViewModel
{
    private readonly string gameId;

    public EditGameInfoDrawerViewModel(GamesWorkspaceContext context, GameDetails game)
        : base(context)
    {
        gameId = game.Entry.Id;
        Title = game.Entry.Title;
        Categories = new(game.Entry.Categories);
        var upstream = (game with { Overrides = new Dictionary<string, string>(StringComparer.Ordinal) }).Fields;
        Fields = Editable
            .Select(name => new GameFieldEditViewModel(
                name,
                game.Fields.FirstOrDefault(field => field.Name.Equals(name, StringComparison.Ordinal)),
                upstream.FirstOrDefault(field => field.Name.Equals(name, StringComparison.Ordinal)),
                game.Overrides.ContainsKey(name)
            ))
            .ToArray();
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private string title = string.Empty;

    public ObservableCollection<string> Categories { get; }
    public IReadOnlyList<GameFieldEditViewModel> Fields { get; }
    private static readonly string[] Editable =
    [
        "Released",
        "Developers",
        "Publishers",
        "Other title",
        "Cover",
        "Description",
    ];

    private bool CanSubmit() => !string.IsNullOrWhiteSpace(Title);

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private Task SubmitAsync(CancellationToken token) =>
        ExecuteTrackedAsync(
            async _ =>
            {
                Context.Operations.EditInfo(
                    gameId,
                    Title.Trim(),
                    Categories.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(),
                    Fields
                        .Where(field => field.Changed)
                        .ToDictionary(field => field.Name, field => field.Override, StringComparer.Ordinal)
                );
                await Context.RefreshAsync(gameId);
                Context.Toasts.Show("Changes saved.");
                Context.CloseDrawer();
            },
            token
        );
}
