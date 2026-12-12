using LazyTuiHub.Interaction;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Sdk;

public class PluginServices(string id)
{
    public string Id { get; } = id;
    public IServiceCollection Services { get; } = new ServiceCollection();
    internal Dictionary<string, Func<IServiceProvider, CapabilityGroup>> Capabilities { get; } =
        new(StringComparer.Ordinal);

    public void AddCapabilities<T>(string name, Func<IServiceProvider, T>? factory = null)
        where T : class
    {
        if (factory is null)
            Services.AddTransient<T>();
        Capabilities.Add(name, services =>
            CapabilityGroup.For(name, () => factory is null ? services.GetRequiredService<T>() : factory(services))
        );
    }
}
