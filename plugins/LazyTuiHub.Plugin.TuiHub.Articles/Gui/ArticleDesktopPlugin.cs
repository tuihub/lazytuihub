using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop;

internal sealed class ArticleDesktopPlugin : IPluginFrontend
{
    public void Configure(PluginServices registration)
    {
        registration.AddWorkspace<ArticleWorkspace>("reader", "Reader", "ActionIconBook");
    }
}
