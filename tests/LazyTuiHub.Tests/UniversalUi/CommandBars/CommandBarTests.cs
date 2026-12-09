using Avalonia.Controls;
using Avalonia.VisualTree;
using Xunit;
using CommandBar = LazyTuiHub.UniversalUi.CommandBar;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class CommandBarTests
{
    [Fact]
    public Task PrimaryActionsAndVisibleOverflowItemsStayReachable() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var primary = new RecordingCommand();
            var primaryParameter = new object();
            var first = new Button
            {
                Content = "First operation",
                Command = primary,
                CommandParameter = primaryParameter,
            };
            var bar = new CommandBar { OverflowLabel = "Other operations", PrimaryItems = { first } };
            await ui.ShowAsync(bar);
            Assert.DoesNotContain(bar.GetVisualDescendants().OfType<Button>(), button =>
                button.IsEffectivelyVisible
                && Avalonia.Automation.AutomationProperties.GetName(button) == bar.OverflowLabel
            );

            await ui.Driver.ClickAsync(first);
            Assert.Same(primaryParameter, Assert.Single(primary.Parameters));

            var hidden = new MenuItem { Header = "Hidden", IsVisible = false };
            bar.SecondaryItems.Add(hidden);
            await ui.Driver.SettleAsync();
            Assert.DoesNotContain(bar.GetVisualDescendants().OfType<Button>(), button =>
                button.IsEffectivelyVisible
                && Avalonia.Automation.AutomationProperties.GetName(button) == bar.OverflowLabel
            );

            var overflowCommand = new RecordingCommand();
            var overflowParameter = new object();
            var item = new MenuItem
            {
                Header = "Export",
                Command = overflowCommand,
                CommandParameter = overflowParameter,
            };
            bar.SecondaryItems.Add(item);
            await ui.Driver.SettleAsync();
            var more = DesktopUiDriver.Named<Button>(bar, bar.OverflowLabel);
            await ui.Driver.ClickAsync(more);
            var menu = Assert.IsType<MenuFlyout>(more.Flyout);
            Assert.True(menu.IsOpen);
            await ui.Driver.ClickAsync(item);
            Assert.Same(overflowParameter, Assert.Single(overflowCommand.Parameters));

            bar.SecondaryItems.Clear();
            await ui.Driver.SettleAsync();
            Assert.False(more.IsEffectivelyVisible);
            Assert.False(menu.IsOpen);
        });
}
