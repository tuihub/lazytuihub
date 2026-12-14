using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Gallery;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Gog;

internal static class GogGalleryBinding
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Configure(PluginRegistration registration) =>
        registration.Services.AddSingleton<IGallerySourceProbe, GogGalleryProbe>();
}
