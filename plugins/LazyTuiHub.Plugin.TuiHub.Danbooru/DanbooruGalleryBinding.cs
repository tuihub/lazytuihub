using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Gallery;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Danbooru;

internal static class DanbooruGalleryBinding
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Configure(PluginRegistration registration)
    {
        registration.Services.AddSingleton<DanbooruClient>();
        registration.Services.AddSingleton<DanbooruCatalog>();
        registration.Services.AddSingleton<IGalleryCatalog>(sp => sp.GetRequiredService<DanbooruCatalog>());
        registration.Services.AddSingleton<GalleryAccountProvider, DanbooruAccount>();
        registration.Services.AddSingleton<IGallerySourceProbe, DanbooruFileProbe>();
        registration.AddGalleryProvider("danbooru", sp => sp.GetRequiredService<DanbooruCatalog>());
    }
}
