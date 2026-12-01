using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery;

internal sealed class GalleryPlugin : IPluginFrontend
{
    public void Configure(PluginServices registration) =>
        registration.AddWorkspace<GalleryPage>("gallery", "UI Gallery", UiSymbols.Grid);
}
