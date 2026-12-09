using Avalonia.Controls;

namespace LazyTuiHub.Sdk.Avalonia;

public sealed record DesktopModuleDescriptor(
    string PluginId,
    string Id,
    string Title,
    DesktopModuleOptions Options,
    Func<IServiceProvider, Control> Create
)
{
    public string Key => $"{PluginId}/{Id}";
}
