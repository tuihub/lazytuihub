using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;

namespace LazyTuiHub.UniversalUi;

/// <summary>A horizontal, single-choice selector using Avalonia's item and selection lifecycle.</summary>
/// <remarks>
/// Bind ItemsSource and SelectedItem, and supply ItemTemplate for non-text options.
/// The default mode is Single | AlwaysSelected; collection and enabled-state changes follow ListBox behavior.
/// Use ListBoxItem for inline options or ItemContainerTheme to bind per-option state.
/// Standard ListBox selection and automation contracts remain available.
/// </remarks>
public sealed class SegmentedSelector : ListBox
{
    static SegmentedSelector()
    {
        SelectionModeProperty.OverrideDefaultValue<SegmentedSelector>(
            SelectionMode.Single | SelectionMode.AlwaysSelected
        );
        ItemsPanelProperty.OverrideDefaultValue<SegmentedSelector>(
            new FuncTemplate<Panel?>(() => new SegmentedSelectorPanel())
        );
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!e.Handled && (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.None && (e.Key is Key.Home or Key.End))
            e.Handled = MoveSelection(e.Key == Key.Home ? NavigationDirection.First : NavigationDirection.Last);
        base.OnKeyDown(e);
    }
}
