using LazyTuiHub.Client;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Ui;
using LazyTuiHub.Ui;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Desktop;

internal static class DesktopNavigation
{
    private const string Settings = "settings";
    private const string Operations = "operations";

    internal static IEnumerable<WorkspaceDestination> Utility(IServiceProvider services, string surface)
    {
        var catalog = services.GetRequiredService<CapabilityCatalog>();
        if (surface is Operations)
        {
            yield return new(Operations, "Run Operation", null, () => new OperationsWorkspace(catalog, null), true);
            yield break;
        }
        var available = catalog.Groups.Where(g => g.Available).Select(g => g.Name).ToArray();
        if (surface is Settings)
        {
            yield return new(
                "account",
                "Workspace & Accounts",
                "person.crop.circle",
                () => new OperationsWorkspace(catalog, "access", services.GetService<ClientSession>()),
                true
            );
            var sources = Destinations(services)
                .Select(d => (Destination: d, Settings: d.Open() as IWorkspaceSettings))
                .Where(s => s.Settings is not null)
                .ToArray();
            foreach (var (destination, settings) in sources)
                yield return new(
                    destination.Id,
                    sources.Length == 1 ? "Sources" : destination.Title + " Sources",
                    "tray.full",
                    () => settings!.Settings
                );
            if (available.Contains("plugins", StringComparer.Ordinal))
            {
                yield return new("plugins", "Plugins", "puzzlepiece.extension", () =>
                    new PluginSettings(services.GetRequiredService<PluginOperations>())
                );
            }
            if (available.Contains("dao", StringComparer.Ordinal))
            {
                yield return new("dao", "Storage Retention", "internaldrive", () =>
                    new RetentionSettings(
                        services.GetRequiredService<PluginRuntime>().Retention,
                        services.GetRequiredService<ResourceAccess>()
                    )
                );
            }
            yield break;
        }
        foreach (var group in available)
        {
            if (surface is "diagnostics" && group is not ("workflow" or "plugins" or "dao"))
                continue;
            yield return new(
                group,
                group is "dao" ? "Storage Retention" : group,
                null,
                () => new OperationsWorkspace(catalog, group),
                true
            );
        }
    }

    internal static IEnumerable<WorkspaceDestination> Destinations(IServiceProvider services)
    {
        var catalog = services.GetRequiredService<CapabilityCatalog>();
        var runtime = services.GetService<PluginRuntime>();
        var signedOut = services.GetService<ClientSession>() is { Token: null };
        if (runtime is not null && signedOut)
        {
            yield return new(
                Operations,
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
            Operations,
            "Operations",
            "ActionIconSearch",
            () => new OperationsWorkspace(catalog, null),
            DisplayActionResult: true
        );
    }
}
