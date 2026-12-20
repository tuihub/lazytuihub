using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Sdk;

public class PluginServices(string id)
{
    public string Id { get; } = id;
    public IServiceCollection Services { get; } = new ServiceCollection();
    internal Dictionary<string, (Type TargetType, Func<IServiceProvider, object> Resolve)> CapabilityTargets { get; } =
        new(StringComparer.Ordinal);

    public void AddCapabilities<T>(string name, Func<IServiceProvider, T>? factory = null)
        where T : class
    {
        if (factory is null)
            Services.AddTransient<T>();
        CapabilityTargets.Add(
            name,
            (typeof(T), services => factory is null ? services.GetRequiredService<T>() : factory(services))
        );
    }
}
