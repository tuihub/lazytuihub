using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web.Endpoints;

internal static class DaoEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/web/dao", List);
        app.MapPost("/api/web/dao/retention", ManageRetentionAsync);
    }

    private static IResult List(ResourceAccess access, PluginRuntime plugins) =>
        WebApiHelpers.Run(() =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            return WebApiHelpers.Json(
                new
                {
                    cleanupNotice = RetentionRuntime.CleanupNotice,
                    providers = plugins.Daos.List(),
                    requirements = plugins
                        .List()
                        .Select(plugin => new
                        {
                            plugin = plugin.Saved.Spec.Id,
                            daoRequirements = plugin.Saved.Declaration.DaoRequirements,
                            daoOffers = plugin.Saved.Declaration.DaoOffers,
                            activation = plugin.Activation,
                            reason = plugin.Reason,
                        })
                        .ToArray(),
                    retention = plugins.Retention.List(),
                }
            );
        });

    private static Task<IResult> ManageRetentionAsync(
        HttpRequest request,
        ResourceAccess access,
        PluginRuntime plugins,
        IWebEventBroadcaster broadcaster,
        CancellationToken token
    ) =>
        WebApiHelpers.RunAsync(async () =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            var body = await WebApiHelpers.ReadBodyAsync<RetentionActionRequest>(request, token);
            IReadOnlyList<RetentionView> retention;
            switch (body.Action)
            {
                case "clean":
                    retention = plugins.Retention.Clean(DateTimeOffset.UtcNow, token);
                    break;
                case "pause":
                    retention = ToggleRetention(plugins, body, false);
                    break;
                case "resume":
                    retention = ToggleRetention(plugins, body, true);
                    break;
                default:
                    return WebApiHelpers.BadRequest("Choose clean, pause or resume.");
            }
            broadcaster.Publish("host", "dao.changed", new { action = body.Action });
            return WebApiHelpers.Json(new { action = body.Action, retention });
        });

    private static IReadOnlyList<RetentionView> ToggleRetention(
        PluginRuntime plugins,
        RetentionActionRequest body,
        bool enabled
    )
    {
        if (string.IsNullOrWhiteSpace(body.Owner) || string.IsNullOrWhiteSpace(body.Table))
            throw new ArgumentException("Both owner and table are required.", nameof(body));
        plugins.Retention.SetEnabled(body.Owner, new DaoTable(body.Owner, body.Table), enabled);
        return plugins.Retention.List();
    }

    private sealed record RetentionActionRequest(string Action, string? Owner = null, string? Table = null);
}
