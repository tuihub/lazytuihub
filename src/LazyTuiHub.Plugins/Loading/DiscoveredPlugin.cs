namespace LazyTuiHub.Plugins;

internal sealed record DiscoveredPlugin(PluginSpec Spec, string RootDirectory)
{
    internal string AssemblyPath => Path.Combine(RootDirectory, Spec.Assembly);
}
