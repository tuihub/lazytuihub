using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class ProgressIndicatorTests
{
    [Fact]
    public Task PublicAutomationTracksTheStandardRangeAndIndeterminateState() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var progress = new ProgressIndicator();
            AutomationProperties.SetName(progress, "Background operation");
            await ui.ShowAsync(progress);
            var peer = ControlAutomationPeer.CreatePeerForElement(progress);
            Assert.Equal(AutomationControlType.ProgressBar, peer.GetAutomationControlType());
            Assert.Equal("Background operation", peer.GetName());
            Assert.True(progress.IsIndeterminate);
            Assert.Null(peer.GetProvider<IRangeValueProvider>());

            progress.Value = 0.25;
            Assert.True(progress.IsIndeterminate);
            progress.IsIndeterminate = false;
            await ui.Driver.SettleAsync();
            var range = Assert.IsAssignableFrom<IRangeValueProvider>(peer.GetProvider<IRangeValueProvider>());
            Assert.True(range.IsReadOnly);
            Assert.Equal(0, range.Minimum);
            Assert.Equal(1, range.Maximum);
            Assert.Equal(0.25, range.Value);
            progress.Value = 0.75;
            await ui.Driver.SettleAsync();
            Assert.Equal(0.75, range.Value);
            progress.Maximum = 100;
            progress.Minimum = 10;
            progress.Value = 42;
            await ui.Driver.SettleAsync();
            Assert.Equal(10, range.Minimum);
            Assert.Equal(100, range.Maximum);
            Assert.Equal(42, range.Value);
            progress.IsIndeterminate = true;
            await ui.Driver.SettleAsync();
            Assert.True(progress.IsIndeterminate);
            Assert.Null(peer.GetProvider<IRangeValueProvider>());
        });
}
