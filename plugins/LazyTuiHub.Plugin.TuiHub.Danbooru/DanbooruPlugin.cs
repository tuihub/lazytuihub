using LazyTuiHub.Sdk;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Danbooru;

internal sealed class DanbooruPlugin : IApplicationPlugin
{
    private const string GalleryPluginId = "lazytuihub.plugin.tuihub.gallery";

    public void Configure(PluginRegistration registration)
    {
        var worker = registration.Configuration.GetValue<bool>("worker");
        registration.Services.AddKeyedSingleton<HttpMessageHandler>(PluginProject.Id, (_, _) => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                CheckCertificateRevocationList = worker,
                UseProxy = !worker,
            });

        if (registration.HasPeer(GalleryPluginId))
            DanbooruGalleryBinding.Configure(registration);
    }
}
