using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class AddGameDrawerViewModel(GamesWorkspaceContext context) : GameDrawerViewModel(context)
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private string title = string.Empty;

    private bool CanSubmit() => !string.IsNullOrWhiteSpace(Title);

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private Task SubmitAsync(CancellationToken token) =>
        ExecuteTrackedAsync(
            async _ =>
            {
                var game = Context.Operations.Add(Title.Trim());
                await Context.RefreshAsync(game.Id);
                Context.Toasts.Show("Game added.");
                Context.CloseDrawer();
            },
            token
        );
}
