using System.Windows.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed record GameProviderGroupViewModel(
    string Name,
    bool CanConnect,
    string State,
    IReadOnlyList<GameSourceRowViewModel> Accounts,
    ICommand ConnectCommand
);
