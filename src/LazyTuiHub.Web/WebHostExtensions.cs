using LazyTuiHub.Web.Endpoints;
using LazyTuiHub.Web.Events;
using LazyTuiHub.Web.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LazyTuiHub.Web;

public static class WebHostExtensions
{
    public static IServiceCollection AddLazyTuiHubWeb(this IServiceCollection services)
    {
        services.TryAddSingleton<WebEventBroadcaster>();
        services.TryAddSingleton<IWebEventBroadcaster>(provider => provider.GetRequiredService<WebEventBroadcaster>());
        services.TryAddSingleton<WebAssetStore>();
        services.TryAddSingleton<IWebSessionInspector, LocalSessionInspector>();
        return services;
    }

    public static WebApplication MapLazyTuiHubWeb(this WebApplication app)
    {
        BootstrapEndpoints.Map(app);
        NodesEndpoints.Map(app);
        WorkflowEndpoints.Map(app);
        PluginEndpoints.Map(app);
        DaoEndpoints.Map(app);
        CapabilityEndpoints.Map(app);
        FilesystemEndpoints.Map(app);
        WebEventBroadcaster.Map(app);
        WebShellHosting.Map(app);
        return app;
    }

    private sealed class LocalSessionInspector : IWebSessionInspector
    {
        public bool AccessEnabled => false;

        public Interaction.WorkspaceIdentity? Inspect(Microsoft.AspNetCore.Http.HttpContext context) => null;
    }
}
