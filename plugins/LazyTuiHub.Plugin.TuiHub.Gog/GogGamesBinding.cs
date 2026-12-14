using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Games;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Gog;

internal static class GogGamesBinding
{
    private const string GamesPluginId = "lazytuihub.plugin.tuihub.games";

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Configure(PluginRegistration registration) =>
        registration.Services.AddSingleton<IStoreInstallationProbe, GogStoreProbe>();

    internal static (string GameId, string GameTitle)? TryResolveLinkedGame(
        IServiceProvider services,
        IPluginAvailability? availability,
        string gogGameId
    )
    {
        if (availability?.IsActive(GamesPluginId) != true || string.IsNullOrWhiteSpace(gogGameId))
            return null;
        return LookupGame(services, gogGameId);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (string GameId, string GameTitle)? LookupGame(IServiceProvider services, string gogGameId) =>
        services.GetService<IGameReferenceLookup>()?.FindBySource("gog", gogGameId);
}
