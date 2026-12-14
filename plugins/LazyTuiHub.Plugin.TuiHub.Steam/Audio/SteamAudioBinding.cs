using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Audio;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal static class SteamAudioBinding
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Configure(PluginRegistration registration)
    {
        registration.Services.AddSingleton<IAudioWorkProbe, SteamSoundtrackProbe>();
        registration.Services.AddSingleton<SteamAudioCatalog>();
        registration.Services.AddSingleton<IAudioCatalog>(sp => sp.GetRequiredService<SteamAudioCatalog>());
        registration.AddAudioProvider("steam", sp => sp.GetRequiredService<SteamAudioCatalog>());
    }
}
