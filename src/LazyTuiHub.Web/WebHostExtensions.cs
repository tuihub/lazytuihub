using LazyTuiHub.Sdk;
using LazyTuiHub.Web.Endpoints;
using LazyTuiHub.Web.Events;
using LazyTuiHub.Web.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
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

    public static WebApplication MapLazyTuiHubWeb(this WebApplication app, IEndpointRouteBuilder api)
    {
        api.MapGrpcService<ControlServiceEndpoint>();
        WebEventBroadcaster.Map(api);
        WebShellHosting.Map(app);
        return app;
    }

    private sealed class LocalSessionInspector : IWebSessionInspector
    {
        public bool AccessEnabled => false;

        public Interaction.WorkspaceIdentity? Inspect(Microsoft.AspNetCore.Http.HttpContext context) => null;
    }
}
