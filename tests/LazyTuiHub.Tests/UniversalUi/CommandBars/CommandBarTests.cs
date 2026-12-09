using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Xunit;
using CommandBar = LazyTuiHub.UniversalUi.CommandBar;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class CommandBarTests
{
    [Fact]
    public Task ReapplyingTheTemplateKeepsTheOriginalPrimaryControlUsable() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var command = new RecordingCommand();
            var action = new Button { Content = "Primary action", Command = command };
            var bar = new CommandBar { PrimaryItems = { action } };
            await ui.ShowAsync(bar);
            var template = bar.Template;
            bar.Template = null;
            bar.ApplyTemplate();
            bar.Template = template;
            bar.ApplyTemplate();
            await ui.Driver.SettleAsync();
            Assert.Same(action, Assert.Single(bar.PrimaryItems));
            await ui.Driver.ClickAsync(action);
            Assert.Single(command.Parameters);
        });

    [Fact]
    public Task GroupsKeepTheirControlsCommandsAndOverflowReachableAtNarrowWidths() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var direct = new RecordingCommand();
            var disabled = new RecordingCommand();
            disabled.SetEnabled(false);
            var firstParameter = new object();
            var secondParameter = new object();
            var first = new Button
            {
                Content = "First operation",
                Width = 150,
                Command = direct,
                CommandParameter = firstParameter,
            };
            var second = new Button
            {
                Content = "Second operation",
                Width = 150,
                Command = disabled,
                CommandParameter = secondParameter,
            };
            var bar = new CommandBar
            {
                Width = 220,
                VerticalAlignment = VerticalAlignment.Top,
                OverflowLabel = "Other operations",
            };
            bar.PrimaryItems.Add(first);
            bar.PrimaryItems.Add(second);
            await ui.ShowAsync(bar);
            var more = bar.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_Overflow");
            var scroll = bar.GetVisualDescendants()
                .OfType<ScrollViewer>()
                .Single(view => view.Name == "PART_PrimaryScroll");
            Assert.False(more.IsEffectivelyVisible);
            Assert.False(second.IsEffectivelyEnabled);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width);
            Assert.Equal(
                AutomationControlType.ToolBar,
                ControlAutomationPeer.CreatePeerForElement(bar).GetAutomationControlType()
            );

            await ui.Driver.ClickAsync(first);
            Assert.Same(firstParameter, Assert.Single(direct.Parameters));
            Assert.Empty(disabled.Parameters);
            disabled.SetEnabled(true);
            await ui.Driver.SettleAsync();
            Assert.True(second.IsEffectivelyEnabled);
            await ui.Driver.KeyAsync(ui.Window, Key.Tab);
            Assert.True(second.IsKeyboardFocusWithin);
            await ui.Driver.ClickAsync(second);
            Assert.Same(secondParameter, Assert.Single(disabled.Parameters));

            var overflowCommand = new RecordingCommand();
            var overflowParameter = new object();
            var item = new MenuItem
            {
                Header = "Export",
                Command = overflowCommand,
                CommandParameter = overflowParameter,
            };
            var unavailableCommand = new RecordingCommand();
            unavailableCommand.SetEnabled(false);
            var unavailable = new MenuItem { Header = "Unavailable", Command = unavailableCommand };
            bar.SecondaryItems.Add(unavailable);
            bar.SecondaryItems.Add(item);
            await ui.Driver.SettleAsync();
            Assert.True(more.IsEffectivelyVisible);
            Assert.Equal(bar.OverflowLabel, ControlAutomationPeer.CreatePeerForElement(more).GetName());
            var position = more.TranslatePoint(default, bar)!.Value;
            Assert.InRange(position.X, 0, bar.Bounds.Width - more.Bounds.Width);
            await ui.Driver.ClickAsync(more);
            Assert.False(unavailable.IsEffectivelyEnabled);
            var menuRoot = Assert.IsAssignableFrom<TopLevel>(TopLevel.GetTopLevel(item));
            await ui.Driver.KeyAsync(menuRoot, Key.Down);
            Assert.True(item.IsKeyboardFocusWithin);
            await ui.Driver.KeyAsync(menuRoot, Key.Enter);
            Assert.Same(overflowParameter, Assert.Single(overflowCommand.Parameters));
            Assert.Empty(unavailableCommand.Parameters);

            bar.PrimaryItems.Remove(first);
            var third = new Button { Content = "Third operation", Width = 150 };
            bar.PrimaryItems.Add(third);
            await ui.Driver.SettleAsync();
            Assert.DoesNotContain(first, bar.GetVisualDescendants());
            Assert.Contains(third, bar.GetVisualDescendants());
            Assert.True(second.TranslatePoint(default, bar)!.Value.X < third.TranslatePoint(default, bar)!.Value.X);
            await ui.Driver.ClickAsync(more);
            var openedMenu = Assert.IsType<MenuFlyout>(more.Flyout);
            Assert.True(openedMenu.IsOpen);
            bar.SecondaryItems.Clear();
            await ui.Driver.SettleAsync();
            Assert.False(more.IsEffectivelyVisible);
            Assert.False(openedMenu.IsOpen);
        });
}
