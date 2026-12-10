using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Styling;
using Avalonia.VisualTree;
using LazyTuiHub.Desktop;
using LazyTuiHub.UniversalUi;
using Xunit;
using CommandBar = LazyTuiHub.UniversalUi.CommandBar;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class ThemeTests
{
    [Theory]
    [InlineData(AppearanceDesignOption.Fluent, UniversalDesign.Fluent)]
    [InlineData(AppearanceDesignOption.MacOS, UniversalDesign.MacOS)]
    [InlineData(AppearanceDesignOption.Material, UniversalDesign.Material)]
    public Task ProductThemeLoadsComponentTemplatesThemeContextAndDesignContent(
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
                var field = new Field
                {
                    Label = "Collection query",
                    Description = "Search by title",
                    Content = search,
                };
                var selector = new SegmentedSelector { Items = { "One", "Two" } };
                var badge = new Badge { Content = "12", Tone = BadgeTone.Success };
                var defaultBuilds = 0;
                var macBuilds = 0;
                var designContent = new DesignContent
                {
                    Content = "Custom payload",
                    Default = new FuncDataTemplate<string>(
                        (value, _) =>
                        {
                            defaultBuilds++;
                            return new TextBlock { Text = "default:" + value };
                        }
                    ),
                    MacOS = new FuncDataTemplate<string>(
                        (value, _) =>
                        {
                            macBuilds++;
                            return new TextBlock { Text = "macos:" + value };
                        }
                    ),
                };
                var compactBar = new CommandBar
                {
                    PrimaryItems =
                    {
                        new ActionButton { Content = "A" },
                        new ActionButton { Content = "B" },
                        new ActionButton { Content = "C" },
                    },
                };
                var card = new Card
                {
                    Content = new StackPanel { Children = { field, selector, badge, designContent, compactBar } },
                };
                await ui.Driver.ResizeAsync(390, 520);
                await ui.ShowAsync(card);
                Assert.Equal(expected, UniversalStyles.GetDesign(search));
                Assert.Equal(expected, UniversalStyles.GetDesign(selector));
                Assert.NotNull(card.Background);
                Assert.NotNull(search.Template);
                Assert.NotNull(selector.Template);
                Assert.True(selector.Bounds.Height > 0);
                Assert.Contains(search.GetVisualDescendants().OfType<PathIcon>(), icon => icon.Data is not null);

                var theme = UniversalTheme.Of(card);
                Assert.Equal(expected, theme.Design);
                Assert.False(theme.IsDark);
                Assert.NotNull(theme.SurfaceBrush);
                Assert.NotNull(theme.AccentBrush);
                Assert.NotNull(theme.PrimaryForeground);
                Assert.True(theme.ControlHeight > 0);
                Assert.True(theme.SpaceMd > 0);

                ui.Window.RequestedThemeVariant = ThemeVariant.Dark;
                await ui.Driver.SettleAsync();
                Assert.True(UniversalTheme.Of(card).IsDark);
                ui.Window.RequestedThemeVariant = ThemeVariant.Light;
                await ui.Driver.SettleAsync();

                var renderedText = Assert.Single(designContent.GetVisualDescendants().OfType<TextBlock>());
                if (expected == UniversalDesign.MacOS)
                {
                    Assert.Equal(0, defaultBuilds);
                    Assert.Equal(1, macBuilds);
                    Assert.Equal("macos:Custom payload", renderedText.Text);
                }
                else
                {
                    Assert.Equal(1, defaultBuilds);
                    Assert.Equal(0, macBuilds);
                    Assert.Equal("default:Custom payload", renderedText.Text);
                }

                Assert.NotNull(badge.Background);
                Assert.NotNull(badge.Foreground);
                if (expected == UniversalDesign.Material)
                {
                    Assert.True(badge.CornerRadius.TopLeft >= 999);
                    Assert.Equal(2, compactBar.PrimaryItems.Count(item => item.IsVisible));
                    Assert.True(compactBar.HasSecondaryItems);
                }
                else
                {
                    Assert.Equal(3, compactBar.PrimaryItems.Count(item => item.IsVisible));
                }

                var peer = ControlAutomationPeer.CreatePeerForElement(search);
                Assert.Equal(field.Label, peer.GetName());
                field.ErrorText = "Enter a title";
                Assert.Equal($"{field.Description}{Environment.NewLine}{field.ErrorText}", peer.GetHelpText());
                await ui.Driver.TypeAsync(search, "Updated query");
                Assert.Equal("Updated query", state.Query);
                field.ErrorText = string.Empty;
                Assert.Equal(field.Description, peer.GetHelpText());
            },
            productDesign
        );
}
