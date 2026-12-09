using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop;

internal sealed class ArticleDesktopPlugin : IPluginFrontend
{
    private const int ReaderOrder = 100;

    public void Configure(PluginServices registration)
    {
        registration.Services.AddSingleton(services => new ReaderWorkspaceViewModel(
            services.GetRequiredService<ArticleOperations>(),
            services.GetRequiredService<RunDesktopOperation>(),
            services.GetRequiredService<ILoggerFactory>(),
            services.GetRequiredService<IDesktopPlatformService>(),
            services.GetRequiredService<IToastService>(),
            services.GetService<Func<IArticleSources?>>()?.Invoke()
        ));
        registration.AddDesktopPage<ReaderWorkspaceView, ReaderWorkspaceViewModel>(
            "reader",
            "Reader",
            new()
            {
                Icon = UniversalSymbol.Reader,
                Order = ReaderOrder,
                SupportsRemote = true,
            }
        );
    }
}
