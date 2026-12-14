using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Gog;

internal sealed class GogPlugin : IApplicationPlugin
{
    private const string GamesPluginId = "lazytuihub.plugin.tuihub.games";
    private const string GalleryPluginId = "lazytuihub.plugin.tuihub.gallery";
    private const string AudioPluginId = "lazytuihub.plugin.tuihub.audio";

    public void Configure(PluginRegistration registration)
    {
        if (registration.HasPeer(GamesPluginId))
            GogGamesBinding.Configure(registration);
        if (registration.HasPeer(GalleryPluginId))
            GogGalleryBinding.Configure(registration);
        if (registration.HasPeer(AudioPluginId))
            GogAudioBinding.Configure(registration);
    }
}
