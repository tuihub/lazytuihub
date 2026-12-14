using LazyTuiHub.Plugin.TuiHub.Gallery;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Gog;

internal sealed class GogGalleryProbe(IServiceProvider services, IPluginAvailability? availability = null)
    : IGallerySourceProbe
{
    private const int ProbeOrder = 30;

    public int Order => ProbeOrder;

    public GalleryObservationHint? Inspect(string scanRoot, FileInfo file)
    {
        if (file.DirectoryName is null)
            return null;
        var receipt = GogManifestReader.FindNearestReceipt(file.DirectoryName, scanRoot);
        if (receipt is null)
            return null;

        var linked = GogGamesBinding.TryResolveLinkedGame(services, availability, receipt.GameId);
        var isScreenshot = file.FullName.Contains("screenshot", StringComparison.OrdinalIgnoreCase);

        return new GalleryObservationHint(
            Provider: "gog",
            ExternalId: receipt.GameId,
            Category: isScreenshot ? "Screenshot" : "Artwork",
            GameId: linked?.GameId,
            GameTitle: linked?.GameTitle ?? receipt.Name
        );
    }
}
