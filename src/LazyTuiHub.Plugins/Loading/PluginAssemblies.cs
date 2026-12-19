using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace LazyTuiHub.Plugins;

public sealed class PluginAssemblies : IDisposable
{
    private readonly Dictionary<string, string> entries = new(StringComparer.OrdinalIgnoreCase);

    internal void Discover(string directory, IEnumerable<PluginSpec> specs) =>
        Discover(specs.Select(spec => new DiscoveredPlugin(spec, directory)));

    internal void Discover(IEnumerable<DiscoveredPlugin> plugins)
    {
        foreach (var plugin in plugins)
        {
            var path = Path.GetFullPath(plugin.AssemblyPath);
            if (File.Exists(path))
                entries.TryAdd(Path.GetFileNameWithoutExtension(path), path);
        }
    }

    private readonly Dictionary<string, AssemblyDependencyResolver> resolvers = new(StringComparer.Ordinal);

    public PluginAssemblies()
    {
        AssemblyLoadContext.Default.Resolving += Resolve;
        AssemblyLoadContext.Default.ResolvingUnmanagedDll += ResolveUnmanaged;
    }

    public T Load<T>(string path, string entryType)
    {
        var assembly = LoadAssembly(path);
        return (T)Activator.CreateInstance(assembly.GetType(entryType, throwOnError: true)!)!;
    }

    internal Assembly LoadAssembly(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Plugin assembly is missing.", path);
        if (!resolvers.ContainsKey(path))
            resolvers.Add(path, new(path));
        var name = AssemblyName.GetAssemblyName(path);
        return AssemblyLoadContext.Default.Assemblies.FirstOrDefault(candidate =>
            AssemblyName.ReferenceMatchesDefinition(candidate.GetName(), name)
        ) ?? AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
    }

    private Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        if (name.Name is not null && entries.TryGetValue(name.Name, out var entry))
            return context.LoadFromAssemblyPath(entry);
        foreach (var resolver in resolvers.Values)
        {
            var path = resolver.ResolveAssemblyToPath(name);
            if (path is not null)
                return context.LoadFromAssemblyPath(path);
        }
        return null;
    }

    private IntPtr ResolveUnmanaged(Assembly requestingAssembly, string unmanagedDllName)
    {
        if (
            !string.IsNullOrEmpty(requestingAssembly.Location)
            && resolvers.TryGetValue(requestingAssembly.Location, out var direct)
            && direct.ResolveUnmanagedDllToPath(unmanagedDllName) is { } directPath
            && File.Exists(directPath)
        )
            return NativeLibrary.Load(directPath);

        foreach (var resolver in resolvers.Values)
        {
            var path = resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
            if (path is not null && File.Exists(path))
                return NativeLibrary.Load(path);
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        AssemblyLoadContext.Default.Resolving -= Resolve;
        AssemblyLoadContext.Default.ResolvingUnmanagedDll -= ResolveUnmanaged;
    }
}
