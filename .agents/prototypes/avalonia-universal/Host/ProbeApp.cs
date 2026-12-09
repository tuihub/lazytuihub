using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using AvaloniaUniversal.Host.Designs;
using AvaloniaUniversal.Measurement;

namespace AvaloniaUniversal.Host;

internal sealed class ProbeApp : Application
{
    private IStyle? theme;

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new ExperimentWindow(Program.Design, Program.Semantic);
            desktop.MainWindow = window;
            if (Program.NativeProbeOutput is { } output)
                window.Opened += (_, _) => Program.NativeProbeTask = RunNativeProbeAsync(window, output);
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static async Task<int> RunNativeProbeAsync(ExperimentWindow window, string output)
    {
        try
        {
            await NativeSceneProbe.RunAsync(
                window,
                window.SearchModel,
                () => DialogWindow.Current,
                Path.GetFullPath(output)
            );
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            window.Close();
        }
    }

    internal void SetDesign(DesignPresentation design)
    {
        if (theme is not null)
        {
            Styles.Remove(theme);
            (theme as IDisposable)?.Dispose();
        }
        theme = design.CreateTheme();
        Styles.Add(theme);
    }
}
