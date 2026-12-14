using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Audio;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Gog;

internal static class GogAudioBinding
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Configure(PluginRegistration registration) =>
        registration.Services.AddSingleton<IAudioWorkProbe, GogAudioProbe>();
}
