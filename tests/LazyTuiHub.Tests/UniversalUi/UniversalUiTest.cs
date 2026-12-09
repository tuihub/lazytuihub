using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using LazyTuiHub.Desktop;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

internal static class UniversalUiTest
{
    internal static async Task RunAsync(
        Func<UniversalUiTestContext, Task> test,
        AppearanceDesignOption design = AppearanceDesignOption.Fluent,
        AppearanceSettings? settings = null
    )
    {
        var token = TestContext.Current.CancellationToken;
        if (settings is null)
        {
            settings = new AppearanceSettings(null);
            settings.Save(new(design, ColorMode.Light));
        }
        var appearance = new DesktopAppearance(settings, NullLogger<DesktopAppearance>.Instance);
        await using var session = DesktopTests.StartUiSession(appearance);
        await session.Dispatch(
            async () =>
            {
                using var context = new UniversalUiTestContext(token);
                await test(context);
                return true;
            },
            token
        );
    }
}

internal sealed class UniversalUiTestContext : IDisposable
{
    private readonly CancellationToken token;
    private readonly DesktopApp application;
    internal Window Window { get; } = new() { Width = 600, Height = 360 };
    internal DesktopUiDriver Driver { get; }
    internal DesktopAppearance Appearance { get; }

    internal UniversalUiTestContext(CancellationToken token)
    {
        this.token = token;
        application = Assert.IsType<DesktopApp>(Application.Current);
        Appearance = application.Appearance;
        Driver = new(Window, token);
    }

    internal async Task ShowAsync(Control content)
    {
        Window.Content = content;
        Window.Show();
        await Driver.SettleAsync();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Window.UpdateLayout();
    }

    internal Task<T> CompleteAsync<T>(Task<T> operation) => operation.WaitAsync(TimeSpan.FromSeconds(5), token);

    public void Dispose()
    {
        foreach (var dialog in Window.OwnedWindows.ToArray())
            dialog.Close();
        Window.Close();
        application.Dispose();
    }
}
