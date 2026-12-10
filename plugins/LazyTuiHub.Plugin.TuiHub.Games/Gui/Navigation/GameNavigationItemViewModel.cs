using CommunityToolkit.Mvvm.ComponentModel;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GameNavigationItemViewModel(
    string title,
    string toolTip,
    string scope,
    GameOrigin? origin,
    int count
) : ObservableObject
{
    public string Scope { get; } = scope;
    public GameOrigin? Origin { get; private set; } = origin;
    public UniversalSymbol Icon => ResolveIcon();

    [ObservableProperty]
    private string title = title;

    [ObservableProperty]
    private string toolTip = toolTip;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Badge))]
    [NotifyPropertyChangedFor(nameof(NeedsMatch))]
    private int count = count;

    public string? Badge => Count > 0 ? Count.ToString(System.Globalization.CultureInfo.CurrentCulture) : null;
    public bool NeedsMatch => Scope is "Needs match" && Count > 0;

    public override string ToString() => Title;

    internal void Update(string nextTitle, string nextToolTip, GameOrigin? nextOrigin, int nextCount)
    {
        Origin = nextOrigin;
        Title = nextTitle;
        ToolTip = nextToolTip;
        Count = nextCount;
    }

    private UniversalSymbol ResolveIcon()
    {
        if (Origin is not null)
            return Origin.Local ? UniversalSymbol.Folder : UniversalSymbol.Account;
        return Scope switch
        {
            "Installed" => UniversalSymbol.Folder,
            "Online" => UniversalSymbol.CloudSync,
            "Needs match" => UniversalSymbol.Warning,
            _ => UniversalSymbol.Games,
        };
    }
}
