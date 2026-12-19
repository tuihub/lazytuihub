namespace LazyTuiHub.Plugins;

public sealed record PluginSelection(string Id, string? Assembly = null, bool Required = false);
