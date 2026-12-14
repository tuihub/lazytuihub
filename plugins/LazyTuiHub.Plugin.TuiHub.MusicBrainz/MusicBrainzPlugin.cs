using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.MusicBrainz;

internal sealed class MusicBrainzPlugin : IApplicationPlugin
{
    private const string AudioPluginId = "lazytuihub.plugin.tuihub.audio";

    public void Configure(PluginRegistration registration)
    {
        if (registration.HasPeer(AudioPluginId))
            MusicBrainzAudioBinding.Configure(registration);
    }
}
