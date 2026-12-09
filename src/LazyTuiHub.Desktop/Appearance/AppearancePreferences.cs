using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Desktop;

public sealed record AppearancePreferences(
    AppearanceDesignOption Design = AppearanceDesignOption.Automatic,
    ColorMode Color = ColorMode.System,
    bool ReduceMotion = false
);
