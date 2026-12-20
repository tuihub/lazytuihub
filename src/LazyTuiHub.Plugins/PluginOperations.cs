using System.Text.Json;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

public sealed class PluginOperations(PluginRuntime plugins)
{
    [Capability("List plugin status and tasks.")]
    public async Task<object> List(CancellationToken token) =>
        new
        {
            plugins.DiscoveryError,
            Plugins = plugins.List(),
            Tasks = await plugins.Tasks.ListAsync(token),
        };

    [Capability("Inspect one plugin and its declarations.")]
    public PluginView Inspect(string plugin) =>
        plugins.List().Single(p => p.Saved.Spec.Id.Equals(plugin, StringComparison.Ordinal));

    [Capability("Enable a plugin on the next start.")]
    public object Enable(string plugin) => SetEnabled(plugin, true);

    [Capability("Disable a plugin on the next start.")]
    public object Disable(string plugin) => SetEnabled(plugin, false);

    private object SetEnabled(string plugin, bool enabled)
    {
        plugins.SetEnabled(plugin, enabled);
        return new { Plugin = plugin, RestartRequired = true };
    }

    [Capability("Apply a JSON settings file on the next start.")]
    public async Task<object> Configure(string plugin, string file, CancellationToken token)
    {
        using var settings = JsonDocument.Parse(await File.ReadAllTextAsync(file, token));
        plugins.SetSettings(plugin, settings.RootElement);
        return new { Plugin = plugin, RestartRequired = true };
    }

    [Capability(
        "Remove a plugin's isolated data storage without touching binaries or metadata.",
        DataLossNotice = "This permanently deletes all stored data belonging to the plugin."
    )]
    public object RemoveData(string plugin) => new { Plugin = plugin, Removed = plugins.RemoveData(plugin) };

    [Capability("Remove a plugin's saved host catalog metadata without touching binaries or stored data.")]
    public object RemoveMetadata(string plugin) => new { Plugin = plugin, Removed = plugins.RemoveMetadata(plugin) };
}
