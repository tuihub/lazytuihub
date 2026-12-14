using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Audio;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.MusicBrainz;

internal static class MusicBrainzAudioBinding
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Configure(PluginRegistration registration)
    {
        var workerMode = registration.Configuration.GetValue<bool>("worker");
        var services = registration.Services;
        services.AddKeyedSingleton<HttpMessageHandler>(PluginProject.Id, (_, _) => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                CheckCertificateRevocationList = workerMode,
                UseProxy = !workerMode,
            });
        services.AddSingleton<MusicBrainzClient>();
        services.AddSingleton<MusicBrainzCatalog>();
        services.AddSingleton<IAudioCatalog>(static sp => sp.GetRequiredService<MusicBrainzCatalog>());
        services.AddSingleton<AudioAccountProvider, MusicBrainzAccount>();
        services.AddSingleton<IAudioWorkProbe, MusicBrainzTagProbe>();
        registration.AddAudioProvider("musicbrainz", static sp => sp.GetRequiredService<MusicBrainzCatalog>());
    }
}
