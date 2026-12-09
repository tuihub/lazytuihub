using System.Collections.ObjectModel;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class SegmentedSelectorTests
{
    [Fact]
    public Task KeyboardSkipsDisabledOptionsAndReplacementDetachesTheOldCollection() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var first = new ListBoxItem { Content = "First" };
            var unavailable = new ListBoxItem { Content = "Unavailable", IsEnabled = false };
            var last = new ListBoxItem { Content = "Last" };
            var original = new ObservableCollection<ListBoxItem> { first, unavailable, last };
            var selector = new SegmentedSelector { ItemsSource = original };
            await ui.ShowAsync(selector);
            Assert.Same(first, selector.SelectedItem);
            Assert.True(first.Focus());
            await ui.Driver.KeyAsync(ui.Window, Key.Right);
            Assert.Same(last, selector.SelectedItem);
            Assert.True(last.IsKeyboardFocusWithin);
            await ui.Driver.KeyAsync(ui.Window, Key.Home);
            Assert.Same(first, selector.SelectedItem);
            await ui.Driver.KeyAsync(ui.Window, Key.End);
            Assert.Same(last, selector.SelectedItem);

            var selection = Assert.IsAssignableFrom<ISelectionProvider>(
                ControlAutomationPeer.CreatePeerForElement(selector)
            );
            var selected = Assert.IsAssignableFrom<ISelectionItemProvider>(
                ControlAutomationPeer.CreatePeerForElement(last)
            );
            Assert.False(selection.CanSelectMultiple);
            Assert.True(selection.IsSelectionRequired);
            Assert.True(selected.IsSelected);
            Assert.Single(selection.GetSelection());

            var replacement = new ObservableCollection<ListBoxItem>
            {
                new() { Content = "Replacement one" },
                new() { Content = "Replacement two" },
            };
            selector.ItemsSource = replacement;
            original.Add(new() { Content = "Detached option" });
            await ui.Driver.SettleAsync();
            Assert.Equal(replacement.Count, selector.Items.Count);
            Assert.Contains(Assert.IsType<ListBoxItem>(selector.SelectedItem), replacement);
            replacement.RemoveAt(selector.SelectedIndex);
            await ui.Driver.SettleAsync();
            Assert.Same(Assert.Single(replacement), selector.SelectedItem);
        });
}
