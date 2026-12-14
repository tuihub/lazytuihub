using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Games;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Bangumi;

internal static class BangumiGamesBinding
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Configure(PluginRegistration registration)
    {
        var apiEndpoint = registration.Configuration["Games:bangumi:ApiEndpoint"];
        registration.Services.AddSingleton<GameAccountProvider>(_ => new BangumiAccount(apiEndpoint));
        var catalog = new BangumiGameCatalog();
        catalog.Configure(registration);
    }
}
