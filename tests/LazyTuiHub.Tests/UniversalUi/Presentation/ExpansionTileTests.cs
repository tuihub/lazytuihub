using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class ExpansionTileTests
{
    [Fact]
    public Task HeaderBindingAndStandardExpansionKeepTheConsumersContent() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var state = new InputState();
            var editor = new TextBox { Text = "Unsaved detail" };
            var tile = new ExpansionTile { Content = editor };
            tile.Bind(ExpansionTile.TitleProperty, new Binding(nameof(InputState.Query)) { Source = state });
            await ui.ShowAsync(tile);
            var peer = ControlAutomationPeer.CreatePeerForElement(tile);
            var expansion = Assert.IsAssignableFrom<IExpandCollapseProvider>(
                peer.GetProvider<IExpandCollapseProvider>()
            );
            Assert.Equal(state.Query, peer.GetName());
            Assert.False(tile.IsExpanded);
            expansion.Expand();
            await ui.Driver.SettleAsync();
            Assert.True(tile.IsExpanded);
            Assert.True(editor.IsEffectivelyVisible);

            state.Query = "Updated heading";
            await ui.Driver.SettleAsync();
            Assert.Equal(state.Query, peer.GetName());
            Assert.Contains(tile.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == state.Query);
            expansion.Collapse();
            await ui.Driver.SettleAsync();
            Assert.False(tile.IsExpanded);
            Assert.False(editor.IsEffectivelyVisible);
            expansion.Expand();
            await ui.Driver.SettleAsync();
            Assert.Same(editor, tile.Content);
            Assert.Equal("Unsaved detail", editor.Text);
        });
}
