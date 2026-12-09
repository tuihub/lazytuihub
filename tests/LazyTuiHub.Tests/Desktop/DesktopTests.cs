using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using LazyTuiHub.Desktop;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LazyTuiHub.Tests;

[Collection(AvaloniaUiCollection.Name)]
public sealed partial class DesktopTests
{
    private static readonly AsyncLocal<DesktopAppearance?> TestAppearance = new();

    internal static HeadlessUnitTestSession StartUiSession(DesktopAppearance? appearance = null)
    {
        TestAppearance.Value = appearance;
        return HeadlessUnitTestSession.StartNew(typeof(DesktopTests), AvaloniaTestIsolationLevel.PerTest);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure(() => TestAppearance.Value is { } appearance ? new DesktopApp(appearance) : new DesktopApp())
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    private static async Task RunUiAsync(Func<Task> test)
    {
        var token = TestContext.Current.CancellationToken;
        await using var session = StartUiSession();
        await session.Dispatch(
            async () =>
            {
                using var app = Assert.IsType<DesktopApp>(Application.Current);
                await test();
                return true;
            },
            token
        );
    }

    [Fact]
    public void InvalidAppearanceSettingsRemainVisibleAndSaveErrorsAreReported()
    {
        using var workspace = new PluginWorkspace();
        var filename = workspace.Database + ".desktop.json";
        File.WriteAllText(filename, "{ broken json");
        var settings = new AppearanceSettings(filename);
        var appearance = new DesktopAppearance(settings, NullLogger<DesktopAppearance>.Instance);
        Assert.Equal(new(), appearance.Preferences);
        Assert.Contains("Could not load", appearance.Status);
        Assert.Equal("{ broken json", File.ReadAllText(filename));
        settings.Save(new(AppearanceDesignOption.Material, ColorMode.Dark));
        Assert.Equal(new(AppearanceDesignOption.Material, ColorMode.Dark), settings.Load());
        Assert.Throws<IOException>(() => new AppearanceSettings(workspace.Plugins).Save(new()));
    }

    [Fact]
    public async Task DesktopHostStopsBackgroundTasksWithoutStartingAnHttpServer()
    {
        using var workspace = new PluginWorkspace();
        using var host = CreateHost(workspace, backgroundTasks: true);
        var token = TestContext.Current.CancellationToken;
        await host.StartAsync(token);
        Assert.Null(host.Services.GetService<IServer>());
        await host.StopAsync(token);
        var tasks = await host.Services.GetRequiredService<LazyTuiHub.Plugins.PluginRuntime>().TasksAsync(token);
        Assert.Contains(tasks, task => task.Declaration.Id == "rss.refresh");
        Assert.All(tasks, task => Assert.Contains(task.State, new[] { "stopped", "completed" }));
    }

    [Fact]
    public async Task ClosingSessionCancelsAndWaitsForItsInFlightOperation()
    {
        using var session = new DesktopSession();
        var cancelled = false;
        var operation = session.RunAsync(async token =>
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                cancelled = true;
            }
        });
        await session.StopAsync();
        Assert.True(cancelled);
        Assert.True(operation.IsCompletedSuccessfully);
    }

    private static IHost CreateHost(
        PluginWorkspace workspace,
        bool backgroundTasks = false,
        Action<IServiceCollection>? configure = null
    ) =>
        ApplicationHost.CreateDesktop(
            [
                "--database",
                workspace.Database,
                "--desktop-settings",
                workspace.Database + ".desktop.json",
                "--plugin-directory",
                workspace.Plugins,
                "--demo",
                backgroundTasks ? "false" : "true",
                "--Logging:LogLevel:Default",
                "None",
            ],
            configure
        );

    private static IHost CreateUiHost(PluginWorkspace workspace, DesktopTestPlatform platform, Window owner) =>
        CreateHost(workspace, configure: services =>
        {
            var hostServices = new DesktopHostServices(owner);
            hostServices.Configure(services);
            services.AddSingleton<IDesktopPlatformService>(platform);
            services.AddSingleton<IDesktopNavigationService>(platform);
            services.AddSingleton<IToastService>(_ => hostServices.Toasts);
        });
}
