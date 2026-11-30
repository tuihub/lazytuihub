using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.TransferFixture;

internal sealed class TransferPlugin : IPluginFrontend
{
    public void Configure(PluginServices registration)
    {
        if (
            string.Equals(Environment.GetEnvironmentVariable("WORKSPACE_REVIEW_PREVIEW"), "1", StringComparison.Ordinal)
        )
            return;
        ReviewDriver.Schedule();
        registration.AddWorkspace<Transfers>("transfers", "Transfers");
    }
}
