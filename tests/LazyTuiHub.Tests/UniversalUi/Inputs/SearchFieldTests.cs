using Avalonia.Controls;
using Avalonia.Data;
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
            await ui.ShowAsync(search);
            var clear = DesktopUiDriver.Named<Button>(search, search.ClearButtonText);
            Assert.Equal(state.Query, search.Text);

            await ui.Driver.ClickAsync(clear);
            Assert.Equal(string.Empty, state.Query);
            Assert.Equal(string.Empty, search.Text);
            Assert.True(search.IsKeyboardFocusWithin);
            Assert.False(clear.IsEffectivelyVisible);

            state.Query = "model update after clearing";
            await ui.Driver.SettleAsync();
            Assert.Equal(state.Query, search.Text);
            Assert.True(clear.IsEffectivelyVisible);
            await ui.Driver.TypeAsync(search, "typed after clearing");
            Assert.Equal("typed after clearing", state.Query);

            search.IsReadOnly = true;
            await ui.Driver.SettleAsync();
            Assert.False(clear.IsEffectivelyVisible);
        });
}
