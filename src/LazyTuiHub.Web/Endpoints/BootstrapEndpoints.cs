using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web.Endpoints;

internal static class BootstrapEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/web/status", Status);
        app.MapGet("/api/web/bootstrap", Bootstrap);
    }

    private static IResult Status(IWebSessionInspector inspector, ExecutionTopology topology) =>
        WebApiHelpers.Json(new { accessEnabled = inspector.AccessEnabled, clusterId = topology.Instance });

    private static IResult Bootstrap(
        HttpContext context,
        IWebSessionInspector inspector,
        ResourceAccess access,
        PluginRuntime plugins,
        ExecutionTopology topology
    ) =>
        WebApiHelpers.Run(() =>
        {
            var identity = inspector.Inspect(context);
            var canManageOperations = access.Allows(ResourceUri.SystemControl("operations"), AccessMode.Write);
            var session = identity is null
                ? new SessionSummary(
                    "local",
                    access.Account,
                    null,
                    true,
                    canManageOperations,
                    Array.Empty<WorkspaceGrant>()
                )
                : new SessionSummary(
                    identity.Username,
                    identity.Account,
                    identity.Expires,
                    identity.OwnsAccount,
                    canManageOperations,
                    identity.Grants
                );

            var activeViews = plugins
                .List()
                .Where(view => plugins.IsActive(view.Saved.Spec.Id))
                .OrderBy(view => view.Saved.Spec.Id, StringComparer.Ordinal)
                .ToArray();

            var pagesByPlugin = plugins
                .ActivePages.Where(item => IsPagePermitted(access, item.Page))
                .GroupBy(item => item.Owner, StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group =>
                        group
                            .Select(item => item.Page)
                            .OrderBy(page => page.Order)
                            .ThenBy(page => page.Title, StringComparer.Ordinal)
                            .ThenBy(page => page.Id, StringComparer.Ordinal)
                            .ToArray(),
                    StringComparer.Ordinal
                );

            var webPlugins = new List<WebPluginSummary>();
            var flatPages = new List<WebPageSummary>();

            foreach (var view in activeViews)
            {
                var spec = view.Saved.Spec;
                var id = spec.Id;
                var entryUrl =
                    spec.WebEntry is { Length: > 0 } entry && plugins.HasWebAsset(id, entry)
                        ? $"/plugins/{id}/ui/{entry}"
                        : null;
                var styleUrl =
                    entryUrl is not null && plugins.HasWebAsset(id, "style.css") ? $"/plugins/{id}/ui/style.css" : null;
                var declaredPages = pagesByPlugin.GetValueOrDefault(id) ?? [];
                if (entryUrl is null && declaredPages.Length == 0)
                    continue;

                var pluginPages = declaredPages
                    .Select(page => new PluginPageDescriptor(page.Id, page.Title, page.Icon, page.Order))
                    .ToArray();
                webPlugins.Add(new(id, spec.Name, spec.Version, entryUrl, styleUrl, pluginPages));
                foreach (var page in declaredPages)
                    flatPages.Add(new(id, page.Id, page.Title, page.Icon, page.Order, entryUrl, styleUrl));
            }

            var orderedPages = flatPages
                .OrderBy(page => page.Order)
                .ThenBy(page => page.Title, StringComparer.Ordinal)
                .ThenBy(page => page.PluginId, StringComparer.Ordinal)
                .ThenBy(page => page.Id, StringComparer.Ordinal)
                .ToArray();

            return WebApiHelpers.Json(
                new
                {
                    accessEnabled = inspector.AccessEnabled,
                    session,
                    activePluginIds = activeViews.Select(view => view.Saved.Spec.Id).ToArray(),
                    plugins = webPlugins,
                    pages = orderedPages,
                    cluster = new
                    {
                        id = topology.Instance,
                        resources = topology.Resources.Order(StringComparer.Ordinal).ToArray(),
                        peerCount = topology.Peers.Count,
                    },
                }
            );
        });

    private static bool IsPagePermitted(ResourceAccess access, DeclaredPage page)
    {
        if (page.RequiredReadResource is not { } required)
            return true;
        var uri = required.UriFor(access.Account);
        if (access.Allows(uri, required.Mode))
            return true;
        if (required.Mode != AccessMode.Read)
            return false;
        var children = access.ReadableChildren(uri);
        return children is null || children.Length > 0;
    }

    private sealed record SessionSummary(
        string Username,
        string Account,
        DateTimeOffset? ExpiresAt,
        bool OwnsAccount,
        bool CanManageOperations,
        IReadOnlyList<WorkspaceGrant> Grants
    );

    private sealed record PluginPageDescriptor(string Id, string Title, string? Icon, int Order);

    private sealed record WebPluginSummary(
        string PluginId,
        string Name,
        string? Version,
        string? EntryUrl,
        string? StyleUrl,
        IReadOnlyList<PluginPageDescriptor> Pages
    );

    private sealed record WebPageSummary(
        string PluginId,
        string Id,
        string Title,
        string? Icon,
        int Order,
        string? EntryUrl,
        string? StyleUrl
    );
}
