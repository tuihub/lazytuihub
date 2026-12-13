using LazyTuiHub.Plugin.TuiHub.Games;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Gog;

internal sealed class GogPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration) =>
        registration.Services.AddSingleton<IStoreInstallationProbe, GogStoreProbe>();
}
