using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class ReassignEntryDrawerViewModel : GameDrawerViewModel
{
    private readonly GameAvailability entry;
    private readonly string sourceGameId;

    public ReassignEntryDrawerViewModel(GamesWorkspaceContext context, GameDetails game, GameAvailability entry)
        : base(context)
    {
        this.entry = entry;
        sourceGameId = game.Entry.Id;
        title = game.Entry.Title;
        Modes = context.Operations.CanAdd
            ? ["Move to existing game", "Split into new game"]
            : ["Move to existing game"];
        UpdateTargets();
    }

    public string EntryTitle => LibraryText.Name(entry.Provider) + " · " + entry.Label;
    public string EntryDescription => (entry.Location ?? entry.SourceId) + " · " + entry.Status;
    public IReadOnlyList<string> Modes { get; }
    public bool IsSplit => Mode is "Split into new game";
    public string SubmitText => IsSplit ? "Create game & move" : "Move entry";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSplit), nameof(SubmitText))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private string mode = "Move to existing game";

    [ObservableProperty]
    private string query = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private string title;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private GameShelfItem? selectedTarget;

    [ObservableProperty]
    private IReadOnlyList<GameShelfItem> targets = [];

    partial void OnQueryChanged(string value)
    {
        UpdateTargets();
        if (
            SelectedTarget is { } selected
            && !Targets.Any(target => target.Id.Equals(selected.Id, StringComparison.Ordinal))
        )
            SelectedTarget = null;
    }

    private void UpdateTargets() =>
        Targets = Context
            .Operations.Shelf(query: Query)
            .Where(game =>
                !game.Id.Equals(sourceGameId, StringComparison.Ordinal) && Context.Operations.CanEdit(game.Id)
            )
            .ToArray();

    private bool CanSubmit() =>
        IsSplit ? Context.Operations.CanAdd && !string.IsNullOrWhiteSpace(Title) : SelectedTarget is not null;

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private Task SubmitAsync(CancellationToken token) =>
        ExecuteTrackedAsync(
            async _ =>
            {
                var evidence = entry.Location ?? entry.SourceId;
                var target = IsSplit
                    ? Context.Operations.Split(entry.Origin, evidence, Title.Trim()).Id
                    : SelectedTarget!.Id;
                if (!IsSplit)
                    Context.Operations.Assign(entry.Origin, evidence, target);
                await Context.RefreshAsync(target);
                Context.Toasts.Show("Entry moved to this game.");
                Context.CloseDrawer();
            },
            token
        );
}
