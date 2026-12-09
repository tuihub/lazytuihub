using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class ListTileTests
{
    [Fact]
    public Task AccessibleSlotsReadTheirRenderedTemplateAndFollowChanges() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var title = new InputState { Query = "Rendered title" };
            var description = new InputState { Query = "Rendered description" };
            var tile = new ListTile { Title = title, Description = description };
            tile.DataTemplates.Add(
                new FuncDataTemplate<InputState>(
                    (value, _) =>
                    {
                        var text = new TextBlock();
                        text.Bind(TextBlock.TextProperty, new Binding(nameof(InputState.Query)) { Source = value });
                        return text;
                    }
                )
            );
            await ui.ShowAsync(tile);
            var peer = ControlAutomationPeer.CreatePeerForElement(tile);
            Assert.Equal(title.Query, peer.GetName());
            Assert.Equal(description.Query, peer.GetHelpText());
            title.Query = "Updated rendered title";
            description.Query = "Updated rendered description";
            await ui.Driver.SettleAsync();
            Assert.Equal(title.Query, peer.GetName());
            Assert.Equal(description.Query, peer.GetHelpText());
        });
}
