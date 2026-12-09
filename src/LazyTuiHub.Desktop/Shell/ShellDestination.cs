using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Desktop;

public sealed record ShellDestination(
    string Key,
    string Title,
    UniversalSymbol Icon,
    DesktopModuleDescriptor? Module = null
);
