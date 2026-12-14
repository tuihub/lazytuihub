using LazyTuiHub.Plugin.TuiHub.Audio;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Gog;

internal sealed class GogAudioProbe(IServiceProvider services, IPluginAvailability? availability = null)
    : IAudioWorkProbe
{
    private const int ProbeOrder = 30;

    public int Order => ProbeOrder;

    public AudioWorkHint? Inspect(
        string scanRoot,
        string workRoot,
        IReadOnlyList<FileInfo> audioFiles,
        IReadOnlyList<InspectedAudioFile> samples
    )
    {
        var receipt = GogManifestReader.FindNearestReceipt(workRoot, scanRoot);
        if (receipt is null)
            return null;

        var linked = GogGamesBinding.TryResolveLinkedGame(services, availability, receipt.GameId);
        return new AudioWorkHint(
            Provider: "gog",
            ExternalId: receipt.GameId,
            Category: "Soundtrack",
            GameId: linked?.GameId,
            GameTitle: linked?.GameTitle ?? receipt.Name
        );
    }
}
