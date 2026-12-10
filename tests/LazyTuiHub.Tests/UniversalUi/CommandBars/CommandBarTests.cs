using Avalonia.Controls;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi;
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

    [Fact]
    public Task AdaptiveOverflowMovesExcessPrimaryButtonsToMoreAndRestoresWhenWidened() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var invoked = new RecordingCommand();
            var prominent = new ActionButton
            {
                Content = "Primary action",
                Emphasis = ActionEmphasis.Prominent,
                Command = invoked,
                CommandParameter = "primary",
            };
            var flyoutButton = new ActionButton
            {
                Content = "Sort",
                Flyout = new MenuFlyout { Items = { new MenuItem { Header = "By title" } } },
            };
            var overflowTarget = new ActionButton
            {
                Content = "Export catalog",
                Command = invoked,
                CommandParameter = "export",
            };
            var callerHidden = new ActionButton
            {
                Content = "Hidden action",
                IsVisible = false,
                Command = invoked,
                CommandParameter = "hidden",
            };
            var bar = new CommandBar
            {
                Width = 240,
                OverflowLabel = "More actions",
                PrimaryItems = { prominent, flyoutButton, overflowTarget, callerHidden },
            };
            await ui.Driver.ResizeAsync(840, 360);
            await ui.ShowAsync(bar);
            await ui.Driver.SettleAsync();

            Assert.True(prominent.IsVisible);
            Assert.True(flyoutButton.IsVisible);
            Assert.False(overflowTarget.IsVisible);
            Assert.False(callerHidden.IsVisible);

            var more = DesktopUiDriver.Named<Button>(bar, bar.OverflowLabel);
            Assert.True(more.IsEffectivelyVisible);
            await ui.Driver.ClickAsync(more);
            var menu = Assert.IsType<MenuFlyout>(more.Flyout);
            var proxy = Assert.Single(menu.Items.OfType<MenuItem>());
            Assert.Equal("Export catalog", proxy.Header);
            await ui.Driver.ClickAsync(proxy);
            Assert.Equal("export", Assert.Single(invoked.Parameters));

            bar.Width = 760;
            await ui.Driver.SettleAsync();
            Assert.True(overflowTarget.IsVisible);
            Assert.False(callerHidden.IsVisible);
            Assert.False(more.IsEffectivelyVisible);

            bar.Width = 240;
            bar.AutoOverflow = false;
            await ui.Driver.SettleAsync();
            Assert.True(overflowTarget.IsVisible);
            Assert.False(more.IsEffectivelyVisible);
        });
}
