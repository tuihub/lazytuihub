using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Games;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal static class SteamGamesBinding
{
    private const string GamesPluginId = "lazytuihub.plugin.tuihub.games";

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Configure(PluginRegistration registration)
    {
        registration.Services.AddSingleton<GameAccountProvider, SteamAccount>();
        registration.Services.AddSingleton<IInstallationScanner, SteamInstallations>();
        registration.Services.AddSingleton<IStoreInstallationProbe, SteamStoreProbe>();
        registration.Services.AddSingleton<SteamCatalog>();
        registration.Services.AddSingleton<IGameNewsProvider, SteamNews>();
        registration.AddGameProvider("steam", services => services.GetRequiredService<SteamCatalog>());
    }

    internal static (string GameId, string GameTitle)? TryResolveLinkedGame(
        IServiceProvider services,
        IPluginAvailability? availability,
        string appId
    )
    {
        if (availability?.IsActive(GamesPluginId) != true || string.IsNullOrWhiteSpace(appId))
            return null;
        return LookupGame(services, appId);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (string GameId, string GameTitle)? LookupGame(IServiceProvider services, string appId) =>
        services.GetService<IGameReferenceLookup>()?.FindBySource("steam", appId);
}
