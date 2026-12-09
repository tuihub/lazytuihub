using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace LazyTuiHub.Desktop;

public sealed partial class DesktopApp : Application, IDisposable
{
    private DesktopImages? images;
    private readonly string[] arguments;
    private readonly Func<string[], Action<IServiceCollection>, IHost>? createWorkspace;
    public DesktopAppearance Appearance { get; }

    public DesktopApp()
        : this([], null) { }

    public DesktopApp(DesktopAppearance appearance)
        : this([], null, appearance) { }

    public DesktopApp(
        string[] arguments,
        Func<string[], Action<IServiceCollection>, IHost>? createWorkspace,
        DesktopAppearance? appearance = null
    )
    {
        this.arguments = arguments;
        this.createWorkspace = createWorkspace;
        using var config = new ConfigurationManager();
        config.AddEnvironmentVariables().AddCommandLine(arguments);
        var initialDatabase = config["database"];
        var explicitSettings = config["desktop-settings"];
        Appearance = appearance
            ?? new(new AppearanceSettings(explicitSettings), NullLogger<DesktopAppearance>.Instance);
        if (!string.IsNullOrWhiteSpace(initialDatabase))
            Appearance.AttachWorkspace(initialDatabase);
    }

    public override void Initialize()
    {
        images = new DesktopImages();
        AvaloniaXamlLoader.Load(this);
        Appearance.Initialize(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IControlledApplicationLifetime controlled)
            controlled.Exit += ApplicationExited;
        if (createWorkspace is not null && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = DesktopLauncher.CreateWindow(arguments, createWorkspace, Appearance);
        base.OnFrameworkInitializationCompleted();
    }

    private void ApplicationExited(object? sender, ControlledApplicationLifetimeExitEventArgs args) => Dispose();

    public void Dispose()
    {
        images?.Dispose();
        images = null;
        if (ApplicationLifetime is IControlledApplicationLifetime controlled)
            controlled.Exit -= ApplicationExited;
    }
}
