using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.TransferFixture;

internal sealed class TransferPlugin : IPluginFrontend
{
    public void Configure(PluginServices registration)
    {
        ReviewDriver.Schedule();
        registration.AddWorkspace<Transfers>("transfers", "Transfers");
    }
}
