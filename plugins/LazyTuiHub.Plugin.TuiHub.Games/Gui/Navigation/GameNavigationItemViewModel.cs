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
    public string Title { get; } = title;
    public string ToolTip { get; } = toolTip;
    public string Scope { get; } = scope;
    public GameOrigin? Origin { get; } = origin;
    public string? Badge { get; } = count > 0 ? count.ToString(System.Globalization.CultureInfo.CurrentCulture) : null;
    public bool NeedsMatch => Scope is "Needs match" && count > 0;
    public UniversalSymbol Icon => ResolveIcon();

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
