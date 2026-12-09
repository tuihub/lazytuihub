using Avalonia.Automation.Provider;
using Avalonia.Controls.Automation.Peers;

namespace LazyTuiHub.UniversalUi;

public sealed partial class ProgressIndicator
{
    private sealed class ProgressIndicatorAutomationPeer(ProgressIndicator owner)
        : ProgressBarAutomationPeer(owner),
            IRangeValueProvider
    {
        double IRangeValueProvider.Value => owner.IsIndeterminate ? double.NaN : owner.Value;

        protected override object? GetProviderCore(Type providerType) =>
            providerType == typeof(IRangeValueProvider) && owner.IsIndeterminate
                ? null
                : base.GetProviderCore(providerType);
    }
}
