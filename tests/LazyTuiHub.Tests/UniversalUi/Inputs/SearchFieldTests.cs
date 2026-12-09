using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class SearchFieldTests
{
    [Fact]
    public Task ClearPreservesTwoWayBindingAndReturnsEditingFocus() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var state = new InputState();
            var search = new SearchField
            {
                ScopeName = "Search this collection",
                ClearButtonText = "Reset collection search",
                Width = 320,
            };
            search.Bind(
                TextBox.TextProperty,
                new Binding(nameof(InputState.Query)) { Source = state, Mode = BindingMode.TwoWay }
            );
            var next = new Button { Content = "Next control" };
            await ui.ShowAsync(new StackPanel { Children = { search, next } });
            var clear = search
                .GetVisualDescendants()
                .OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == search.ClearButtonText);
            Assert.Equal(state.Query, search.Text);
            Assert.Equal(search.ScopeName, ControlAutomationPeer.CreatePeerForElement(search).GetName());

            Assert.True(next.Focus());
            await ui.Driver.SettleAsync();
            Assert.False(clear.IsEffectivelyVisible);
            Assert.True(search.Focus());
            await ui.Driver.SettleAsync();
            Assert.True(clear.IsEffectivelyVisible);
            await ui.Driver.KeyAsync(ui.Window, Avalonia.Input.Key.Tab);
            Assert.True(clear.IsKeyboardFocusWithin);
            Assert.True(clear.IsEffectivelyVisible);
            await ui.Driver.ClickAsync(clear);
            Assert.Equal(string.Empty, state.Query);
            Assert.Equal(string.Empty, search.Text);
            Assert.True(search.IsKeyboardFocusWithin);
            Assert.False(clear.IsEffectivelyVisible);

            state.Query = "model update after clearing";
            await ui.Driver.SettleAsync();
            Assert.Equal(state.Query, search.Text);
            await ui.Driver.TypeAsync(search, "typed after clearing");
            Assert.Equal("typed after clearing", state.Query);

            search.IsReadOnly = true;
            await ui.Driver.SettleAsync();
            Assert.False(clear.IsEffectivelyVisible);
            search.IsReadOnly = false;
            await ui.Driver.SettleAsync();
            Assert.True(clear.IsEffectivelyVisible);
            search.AcceptsReturn = true;
            await ui.Driver.SettleAsync();
            Assert.False(clear.IsEffectivelyVisible);
            search.AcceptsReturn = false;
            await ui.Driver.SettleAsync();
            Assert.True(clear.IsEffectivelyVisible);

            AutomationProperties.SetName(search, "Consumer supplied search name");
            search.ScopeName = "Another scope";
            Assert.Equal("Consumer supplied search name", ControlAutomationPeer.CreatePeerForElement(search).GetName());
        });
}
