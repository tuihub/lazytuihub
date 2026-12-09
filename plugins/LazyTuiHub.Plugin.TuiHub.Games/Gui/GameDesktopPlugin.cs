using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed class GameDesktopPlugin : IPluginFrontend
{
    private const int NavigationOrder = 200;

    public void Configure(PluginServices registration)
    {
        registration.AddDesktopPage<GamesWorkspaceView, GamesWorkspaceViewModel>(
            "library",
            "Games",
            new()
            {
                Icon = UniversalSymbol.Games,
                Order = NavigationOrder,
                SupportsRemote = false,
            }
        );
        registration.AddDesktopSettingsSection<GameCatalogSettingsView, GameCatalogSettingsViewModel>(
            "catalogs",
            "Game Catalogs & Keys",
            new()
            {
                Icon = UniversalSymbol.FolderSearch,
                Order = NavigationOrder,
                SupportsRemote = false,
            }
        );
    }
}
