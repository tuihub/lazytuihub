using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Sdk.Avalonia;

public sealed record DesktopSettingsSectionOptions
{
    public UniversalSymbol Icon { get; init; } = UniversalSymbol.Plugin;
    public int Order { get; init; } = 500;
    public bool SupportsRemote { get; init; }
    public string? RequiredReadResource { get; init; }
}
