using Avalonia.Controls;

namespace LazyTuiHub.Sdk.Avalonia;

public sealed record DesktopSettingsSectionDescriptor(
    string PluginId,
    string Id,
    string Title,
    DesktopSettingsSectionOptions Options,
    Func<IServiceProvider, Control> Create
)
{
    public string Key => $"{PluginId}/{Id}";
}
