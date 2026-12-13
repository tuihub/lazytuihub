using LazyTuiHub.Sdk;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Core;

internal sealed class CoreLibraryPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        registration.RegisterNodes = (nodes, services) =>
            BuiltInNodes.Register(
                nodes,
                services.GetRequiredService<HttpClient>(),
                registration.Configuration.GetValue<bool>("worker")
                    ? (registration.Configuration.GetSection("Cluster:FetchOrigins").Get<string[]>() ?? [])
                        .Select(value => new Uri(value).GetLeftPart(UriPartial.Authority))
                        .ToHashSet(StringComparer.OrdinalIgnoreCase)
                    : null
            );
    }
}
