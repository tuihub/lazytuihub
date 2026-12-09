using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.VisualTree;
using LazyTuiHub.Desktop;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class ThemeTests
{
    [Theory]
    [InlineData(AppearanceDesignOption.Fluent, UniversalDesign.Fluent)]
    [InlineData(AppearanceDesignOption.MacOS, UniversalDesign.MacOS)]
    [InlineData(AppearanceDesignOption.Material, UniversalDesign.Material)]
    public Task ProductThemeLoadsComponentTemplatesAndAccessibleBindings(
        AppearanceDesignOption productDesign,
        UniversalDesign expected
    ) =>
        UniversalUiTest.RunAsync(
            async ui =>
            {
                var state = new InputState();
                var search = new SearchField();
                search.Bind(
                    TextBox.TextProperty,
                    new Binding(nameof(InputState.Query)) { Source = state, Mode = BindingMode.TwoWay }
                );
                var selector = new SegmentedSelector { Items = { "One", "Two" } };
                var card = new Card
                {
                    Content = new StackPanel
                    {
                        Children =
                        {
                            new Field { Label = "Collection query", Content = search },
                            selector,
                        },
                    },
                };
                await ui.ShowAsync(card);
                Assert.Equal(expected, UniversalStyles.GetDesign(search));
                Assert.Equal(expected, UniversalStyles.GetDesign(selector));
                Assert.NotNull(card.Background);
                Assert.NotNull(search.Template);
                Assert.NotNull(selector.Template);
                Assert.True(selector.Bounds.Height > 0);
                Assert.Contains(search.GetVisualDescendants().OfType<PathIcon>(), icon => icon.Data is not null);
                Assert.Equal("Collection query", ControlAutomationPeer.CreatePeerForElement(search).GetName());
                await ui.Driver.TypeAsync(search, "Updated query");
                Assert.Equal("Updated query", state.Query);
            },
            productDesign
        );
}
