using System.Diagnostics.CodeAnalysis;
using Avalonia;
using LazyTuiHub.Desktop.Connection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LazyTuiHub.Desktop;

public static class DesktopLauncher
{
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned window lifetime drains and disposes its connection manager on close."
    )]
    public static ShellWindow CreateWindow(
        string[] args,
        Func<string[], Action<IServiceCollection>, IHost> createWorkspace,
        DesktopAppearance appearance
    )
    {
        using var config = new ConfigurationManager();
        config.AddEnvironmentVariables().AddCommandLine(args);
        var database = config["database"];
        var settingsPath = config["desktop-settings"]
            ?? (
                database is { Length: > 0 } path
                    ? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "desktop.json")
                    : null
            );
        var window = new ShellWindow();
        var services = new DesktopHostServices(window);
        var manager = new WorkspaceConnectionManager(
            createWorkspace,
            args,
            services.Configure,
            settingsPath is null
                ? null
                : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsPath))!, "connections.json")
        );
        var root = new AppShellViewModel(manager, services, appearance, database);
        window.DataContext = root;
        _ = new ShellWindowLifetime(window, root);
        return window;
    }

    public static int Run(string[] args, Func<string[], Action<IServiceCollection>, IHost> createWorkspace)
    {
        using var app = new DesktopApp(args, createWorkspace);
        return AppBuilder.Configure(() => app).UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);
    }
}
