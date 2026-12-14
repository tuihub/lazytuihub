using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Gallery;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal static class SteamGalleryBinding
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Configure(PluginRegistration registration)
    {
        registration.Services.AddSingleton<SteamGalleryProbe>();
        registration.Services.AddSingleton<IGallerySourceProbe>(sp => sp.GetRequiredService<SteamGalleryProbe>());
        registration.Services.AddSingleton<IGalleryScanner, SteamScreenshotScanner>();
    }
}
