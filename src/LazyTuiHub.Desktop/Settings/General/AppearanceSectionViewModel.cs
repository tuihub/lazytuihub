using CommunityToolkit.Mvvm.ComponentModel;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Desktop.Settings.General;

public sealed partial class AppearanceSectionViewModel : DesktopViewModel
{
    private readonly DesktopAppearance appearance;

    public AppearanceSectionViewModel(DesktopAppearance appearance, RunDesktopOperation run)
        : base(run)
    {
        this.appearance = appearance;
        design = appearance.Preferences.Design;
        color = appearance.Preferences.Color;
        reduceMotion = appearance.Preferences.ReduceMotion;
        LoadStatus = appearance.RestartRequired ? null : appearance.Status;
    }

    public IReadOnlyList<AppearanceDesignOption> Designs { get; } = Enum.GetValues<AppearanceDesignOption>();
    public IReadOnlyList<ColorMode> Colors { get; } = Enum.GetValues<ColorMode>();
    public bool RestartRequired => appearance.RestartRequired;

    [ObservableProperty]
    private string? loadStatus;

    [ObservableProperty]
    private AppearanceDesignOption design;

    [ObservableProperty]
    private ColorMode color;

    [ObservableProperty]
    private bool reduceMotion;

    partial void OnDesignChanged(AppearanceDesignOption value) => Save();

    partial void OnColorChanged(ColorMode value) => Save();

    partial void OnReduceMotionChanged(bool value) => Save();

    private void Save()
    {
        ClearError();
        try
        {
            appearance.Change(new(Design, Color, ReduceMotion));
            LoadStatus = null;
            OnPropertyChanged(nameof(RestartRequired));
        }
        catch (Exception error)
        {
            ErrorMessage = $"Could not save appearance settings: {error.GetBaseException().Message}";
        }
    }
}
