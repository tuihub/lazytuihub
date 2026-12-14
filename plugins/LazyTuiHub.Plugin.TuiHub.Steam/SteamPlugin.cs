using LazyTuiHub.Sdk;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal sealed class SteamPlugin : IApplicationPlugin
{
    private const string GamesPluginId = "lazytuihub.plugin.tuihub.games";
    private const string GalleryPluginId = "lazytuihub.plugin.tuihub.gallery";
    private const string AudioPluginId = "lazytuihub.plugin.tuihub.audio";

    public void Configure(PluginRegistration registration)
    {
        var worker = registration.Configuration.GetValue<bool>("worker");
        registration.Services.AddKeyedSingleton<HttpMessageHandler>(PluginProject.Id, (_, _) => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                CheckCertificateRevocationList = worker,
                UseProxy = !worker,
            });
        registration.Services.AddSingleton<SteamStoreClient>();

        if (registration.HasPeer(GamesPluginId))
            SteamGamesBinding.Configure(registration);
        if (registration.HasPeer(GalleryPluginId))
            SteamGalleryBinding.Configure(registration);
        if (registration.HasPeer(AudioPluginId))
            SteamAudioBinding.Configure(registration);
    }
}
