using System.Reflection;
using System.Runtime.Loader;

namespace LazyTuiHub.Plugins;

public sealed class PluginAssemblies : IDisposable
{
    private readonly Dictionary<string, string> entries = new(StringComparer.OrdinalIgnoreCase);

    internal void Discover(string directory, IEnumerable<PluginSpec> specs)
    {
        foreach (var spec in specs)
        {
            var path = Path.GetFullPath(Path.Combine(directory, spec.Assembly));
            if (File.Exists(path))
                entries.TryAdd(Path.GetFileNameWithoutExtension(path), path);
        }
    }

    private readonly Dictionary<string, Func<AssemblyName, string?>> resolvers = new(StringComparer.Ordinal);

    public PluginAssemblies() => AssemblyLoadContext.Default.Resolving += Resolve;

    public T Load<T>(string path, string entryType)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Plugin assembly is missing.", path);
        if (!resolvers.ContainsKey(path))
            resolvers.Add(path, CreateResolver(path));
        var name = AssemblyName.GetAssemblyName(path);
        var assembly = AssemblyLoadContext.Default.Assemblies.FirstOrDefault(candidate =>
            AssemblyName.ReferenceMatchesDefinition(candidate.GetName(), name)
        ) ?? AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
        return (T)Activator.CreateInstance(assembly.GetType(entryType, throwOnError: true)!)!;
    }

    private static Func<AssemblyName, string?> CreateResolver(string entryPath)
    {
        if (!AppContext.TryGetSwitch("LazyTuiHub.Plugins.UseBundleProbing", out var bundleProbing) || !bundleProbing)
            return new AssemblyDependencyResolver(entryPath).ResolveAssemblyToPath;

        var directory = Path.GetDirectoryName(entryPath)!;
        return name =>
        {
            var file = Path.Combine(directory, name.CultureName ?? "", name.Name + ".dll");
            return File.Exists(file) ? file : null;
        };
    }

    private Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        if (name.Name is not null && entries.TryGetValue(name.Name, out var entry))
            return context.LoadFromAssemblyPath(entry);
        foreach (var resolver in resolvers.Values)
        {
            var path = resolver(name);
            if (path is not null)
                return context.LoadFromAssemblyPath(path);
        }
        return null;
    }

    public void Dispose() => AssemblyLoadContext.Default.Resolving -= Resolve;
}
