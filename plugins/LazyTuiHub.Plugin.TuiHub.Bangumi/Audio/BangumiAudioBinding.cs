using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Audio;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Bangumi;

internal static class BangumiAudioBinding
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Configure(PluginRegistration registration)
    {
        var dbPath = registration.Configuration["Audio:bangumi:Database"]
            ?? registration.Configuration["Games:bangumi:Database"]
            ?? Path.GetFullPath(
                Path.Combine(registration.PluginDataDirectory, "..", "..", "catalogs", "bangumi.sqlite")
            );
        var apiEndpoint = registration.Configuration["Audio:bangumi:ApiEndpoint"]
            ?? registration.Configuration["Games:bangumi:ApiEndpoint"];

        registration.Services.AddSingleton(_ => new BangumiAudioCatalog(dbPath));
        registration.Services.AddSingleton<IAudioCatalog>(sp => sp.GetRequiredService<BangumiAudioCatalog>());
        registration.Services.AddSingleton<AudioAccountProvider>(_ => new BangumiAudioAccount(apiEndpoint));
        registration.AddAudioProvider("bangumi", sp => sp.GetRequiredService<BangumiAudioCatalog>());
    }
}
