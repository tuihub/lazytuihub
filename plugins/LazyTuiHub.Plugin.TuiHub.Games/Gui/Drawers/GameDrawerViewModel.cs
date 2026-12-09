using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal abstract partial class GameDrawerViewModel(GamesWorkspaceContext context)
    : DesktopViewModel(context.RunOperation)
{
    protected GamesWorkspaceContext Context { get; } = context;

    [RelayCommand]
    private void Close()
    {
        if (!IsBusy)
            Context.CloseDrawer();
    }
}
