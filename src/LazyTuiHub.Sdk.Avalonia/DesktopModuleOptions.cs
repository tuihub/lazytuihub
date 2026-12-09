using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Sdk.Avalonia;

public sealed record DesktopModuleOptions
{
    public UniversalSymbol Icon { get; init; } = UniversalSymbol.GridView;
    public int Order { get; init; } = 500;
    public bool SupportsRemote { get; init; } = true;
    public string? RequiredReadResource { get; init; }
}
