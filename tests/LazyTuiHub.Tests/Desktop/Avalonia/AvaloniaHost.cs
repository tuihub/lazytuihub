using Avalonia.Controls;
using LazyTuiHub.Desktop;
using LazyTuiHub.Plugin.TuiHub.Articles;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Plugin.TuiHub.Games.Desktop;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.Ui;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Tests;

public sealed partial class DesktopTests
{
    private static IHost CreateAvaloniaHost(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        RegisterAvaloniaPages(builder.Services);
        builder.Services.AddSingleton<RunDesktopOperation>(sp => sp.GetRequiredService<DesktopSession>().RunAsync);
        builder.Services.AddSingleton(
            new AppearanceSettings(
                builder.Configuration["desktop-settings"]
                    ?? Path.Combine(Path.GetTempPath(), "lazytuihub-review-desktop.json")
            )
        );
        builder.Services.AddSingleton<DesktopAppearance>();
        builder.Services.AddSingleton<WorkflowPageState>();
        builder.Services.AddSingleton<PluginsPageState>();
        return ApplicationHost.CreateDesktop(builder);
    }

    private static void RegisterAvaloniaPages(IServiceCollection services)
    {
        services.AddSingleton(sp => new ReaderModel(
            sp.GetRequiredService<ArticleOperations>(),
            sp.GetRequiredService<RunDesktopOperation>(),
            sp.GetRequiredService<ILogger<ReaderModel>>(),
            sp.GetService<Func<IArticleSources?>>()?.Invoke()
        ));
        services.AddSingleton<GamePageModel>();
        services.AddSingleton<GameCovers>();
        services.AddKeyedTransient<Control>((Plugin.TuiHub.Articles.Generated.PluginProject.Id, "reader"), (sp, _) =>
            ActivatorUtilities.CreateInstance<ReaderPage>(sp)
        );
        services.AddKeyedTransient<Control>((Plugin.TuiHub.Games.Generated.PluginProject.Id, "library"), (sp, _) =>
            ActivatorUtilities.CreateInstance<GamePage>(sp)
        );
    }
}
