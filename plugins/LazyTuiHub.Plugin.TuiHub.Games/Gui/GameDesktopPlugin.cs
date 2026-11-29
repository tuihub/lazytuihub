using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed class GameDesktopPlugin : IPluginFrontend
{
    public void Configure(PluginServices registration)
    {
        if (registration.Remote)
            return;
        registration.AddWorkspace<GameWorkspace>("library", "Games", "ActionIconGames");
    }
}
