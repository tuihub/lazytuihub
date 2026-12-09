using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LazyTuiHub.UniversalUi.Gallery.Navigation;
using LazyTuiHub.UniversalUi.Gallery.Views;

namespace LazyTuiHub.UniversalUi.Gallery;

public sealed partial class GalleryApp : Application
{
    public override void Initialize()
    {
        Styles.Add(UniversalStyles.CreateTheme(UniversalStyles.ResolveDesign(Program.Options.Design)));
        RequestedThemeVariant = Program.Options.Theme;
        UniversalMotion.SetReducedMotion(this, Program.Options.ReducedMotion);
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
            lifetime.MainWindow = CreateWindow(Program.Options);
        base.OnFrameworkInitializationCompleted();
    }

    internal GalleryWindow CreateWindow(GalleryOptions options)
    {
        var model = new GalleryViewModel(
            options,
            theme => RequestedThemeVariant = theme,
            reduced => UniversalMotion.SetReducedMotion(this, reduced)
        );
        var window = new GalleryWindow { DataContext = model };
        window.Closed += (_, _) => model.Dispose();
        return window;
    }
}
