using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web.Endpoints;

internal static class PluginEndpoints
{
    private const string PluginsChangedEvent = "plugins.changed";

    public static void Map(WebApplication app)
    {
        app.MapGet("/api/web/plugins", ListAsync);
        app.MapPost("/api/web/plugins/{id}/enabled", SetEnabledAsync);
        app.MapPut("/api/web/plugins/{id}/settings", SetSettingsAsync);
        app.MapPost("/api/web/plugins/{id}/hooks/{hook}", InvokeHookAsync);
    }

    private static Task<IResult> ListAsync(ResourceAccess access, PluginRuntime plugins, CancellationToken token) =>
        WebApiHelpers.RunAsync(async () =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            return WebApiHelpers.Json(
                new
                {
                    discoveryError = plugins.DiscoveryError,
                    plugins = plugins.List(),
                    tasks = await plugins.Tasks.ListAsync(token),
                }
            );
        });

    private static Task<IResult> SetEnabledAsync(
        string id,
        HttpRequest request,
        ResourceAccess access,
        PluginRuntime plugins,
        IWebEventBroadcaster broadcaster,
        CancellationToken token
    ) =>
        WebApiHelpers.RunAsync(async () =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            var body = await WebApiHelpers.ReadBodyAsync<EnabledRequest>(request, token);
            plugins.SetEnabled(id, body.Enabled);
            broadcaster.Publish("host", PluginsChangedEvent, new { pluginId = id, enabled = body.Enabled });
            return WebApiHelpers.Json(
                new
                {
                    pluginId = id,
                    enabled = body.Enabled,
                    restartRequired = true,
                }
            );
        });

    private static Task<IResult> SetSettingsAsync(
        string id,
        HttpRequest request,
        ResourceAccess access,
        PluginRuntime plugins,
        IWebEventBroadcaster broadcaster,
        CancellationToken token
    ) =>
        WebApiHelpers.RunAsync(async () =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: token);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return WebApiHelpers.BadRequest("Plugin settings must be a JSON object.");
            plugins.SetSettings(id, document.RootElement);
            broadcaster.Publish("host", PluginsChangedEvent, new { pluginId = id });
            return WebApiHelpers.Json(new { pluginId = id, restartRequired = true });
        });

    private static Task<IResult> InvokeHookAsync(
        string id,
        string hook,
        ResourceAccess access,
        PluginRuntime plugins,
        IServiceProvider services,
        IWebEventBroadcaster broadcaster,
        CancellationToken token
    ) =>
        WebApiHelpers.RunAsync(async () =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            await plugins.InvokeHookAsync(id, hook, services, token);
            broadcaster.Publish("host", PluginsChangedEvent, new { pluginId = id, hook });
            return WebApiHelpers.Json(
                new
                {
                    pluginId = id,
                    hook,
                    completed = true,
                }
            );
        });

    private sealed record EnabledRequest(bool Enabled);
}
