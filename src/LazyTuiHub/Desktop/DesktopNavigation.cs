using LazyTuiHub.Client;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Ui;
using LazyTuiHub.Ui;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Desktop;

internal static class DesktopNavigation
{
    internal static IEnumerable<WorkspaceDestination> Destinations(IServiceProvider services)
    {
        var catalog = services.GetRequiredService<CapabilityCatalog>();
        var runtime = services.GetService<PluginRuntime>();
        var signedOut = services.GetService<ClientSession>() is { Token: null };
        if (runtime is not null && signedOut)
        {
            yield return new(
                "operations",
                "Sign In",
                "ActionIconAccount",
                () => new OperationsWorkspace(catalog, "access"),
                DisplayActionResult: true
            );
            yield break;
        }
        var pages = runtime?.ActivePages.Select(p => (p.Owner, p.Page.Id, p.Page.Title, Icon: p.Page.IconResource))
            ?? services.GetServices<RemotePage>().Select(p => (p.Owner, p.Id, p.Title, Icon: (string?)p.Icon));
        foreach (var (owner, id, title, icon) in pages)
            yield return new(owner + "/" + id, title, icon, () =>
                services.GetRequiredKeyedService<IWorkspacePage>((owner, id))
            );
        if (signedOut)
            yield return new(
                "signin",
                "Sign In",
                "ActionIconAccount",
                () => new OperationsWorkspace(catalog, "access"),
                DisplayActionResult: true
            );
        yield return new(
            "operations",
            "Operations",
            "ActionIconSearch",
            () => new OperationsWorkspace(catalog, null),
            DisplayActionResult: true
        );
    }
}
