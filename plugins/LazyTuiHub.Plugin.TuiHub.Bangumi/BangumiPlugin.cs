using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Bangumi;

internal sealed class BangumiPlugin : IApplicationPlugin
{
    private const string GamesPluginId = "lazytuihub.plugin.tuihub.games";
    private const string AudioPluginId = "lazytuihub.plugin.tuihub.audio";

    public void Configure(PluginRegistration registration)
    {
        if (registration.HasPeer(GamesPluginId))
            BangumiGamesBinding.Configure(registration);
        if (registration.HasPeer(AudioPluginId))
            BangumiAudioBinding.Configure(registration);
    }
}
