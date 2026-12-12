using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace LazyTuiHub.Plugins;

internal sealed class PluginEndpoints(IEndpointRouteBuilder parent, string pluginId) : IEndpointRouteBuilder
{
    public IServiceProvider ServiceProvider => parent.ServiceProvider;
    public ICollection<EndpointDataSource> DataSources { get; } = new List<EndpointDataSource>();

    public IApplicationBuilder CreateApplicationBuilder() => parent.CreateApplicationBuilder();

    public void Commit()
    {
        if (DataSources.Count == 0)
            return;
        IEndpointRouteBuilder group = parent.MapGroup($"/api/plugins/{pluginId}");
        foreach (var source in DataSources)
            group.DataSources.Add(source);
    }
}
