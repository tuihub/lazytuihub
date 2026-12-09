using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GameNavigationItemViewModel(
    string title,
    string scope,
    GameOrigin? origin,
    int count,
    Action<GameNavigationItemViewModel> select
) : ObservableObject
{
    public string Title { get; } = title;
    public string Scope { get; } = scope;
    public GameOrigin? Origin { get; } = origin;
    public string Badge { get; } = count.ToString(System.Globalization.CultureInfo.CurrentCulture);
    public bool NeedsMatch => Scope is "Needs match" && count > 0;

    [ObservableProperty]
    private bool isSelected;

    [RelayCommand]
    private void Select() => select(this);
}
