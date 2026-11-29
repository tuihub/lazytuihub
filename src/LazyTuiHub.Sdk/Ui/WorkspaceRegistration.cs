using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Sdk.Ui;

public static class WorkspaceRegistration
{
    public static void AddWorkspace<T>(this PluginServices plugin, string id, string title, string? icon = null)
        where T : class, IWorkspacePage
    {
        plugin.Pages.Add(new(id, title, icon));
        plugin.Services.AddKeyedTransient<IWorkspacePage>((plugin.Id, id), (services, _) =>
            ActivatorUtilities.CreateInstance<T>(services)
        );
    }
}
