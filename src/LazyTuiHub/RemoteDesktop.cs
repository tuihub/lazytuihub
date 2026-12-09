using LazyTuiHub.Client;
using LazyTuiHub.Plugins;

namespace LazyTuiHub;

internal static class RemoteDesktop
{
    public static void Configure(HostApplicationBuilder builder, RemoteWorkspace remote, FrontendKind frontend)
    {
        var config = builder.Configuration;
        builder.Services.AddSingleton(_ => remote);
        remote.Configure(builder.Services, HostComposition.PluginDirectory(config), frontend, Console.Error.WriteLine);
    }
}
