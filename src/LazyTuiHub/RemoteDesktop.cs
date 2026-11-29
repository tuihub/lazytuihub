using LazyTuiHub.Client;
using LazyTuiHub.Plugins;
using LazyTuiHub.Ui;

namespace LazyTuiHub;

internal static class RemoteDesktop
{
    public static void Configure(HostApplicationBuilder builder, RemoteWorkspace remote, FrontendKind frontend)
    {
        var config = builder.Configuration;
        builder.Services.AddSingleton(_ => remote);
        var pages = remote.Configure(
            builder.Services,
            HostComposition.PluginDirectory(config),
            frontend,
            Console.Error.WriteLine
        );
        foreach (var (owner, page) in pages)
            builder.Services.AddSingleton(
                new RemotePage(owner, page.Id, page.Title, page.IconResource ?? "ActionIconBook")
            );
    }
}
