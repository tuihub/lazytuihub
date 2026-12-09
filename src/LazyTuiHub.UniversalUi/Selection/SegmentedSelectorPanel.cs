using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace LazyTuiHub.UniversalUi;

// UniformGrid supplies equal widths; ListBox uses this navigation contract to select and focus options.
internal sealed class SegmentedSelectorPanel : UniformGrid, INavigableContainer
{
    public SegmentedSelectorPanel() => Rows = 1;

    IInputElement? INavigableContainer.GetControl(NavigationDirection direction, IInputElement? from, bool wrap)
    {
        if (Children.Count == 0)
            return null;
        if (direction == NavigationDirection.First)
            return Children[0];
        if (direction == NavigationDirection.Last)
            return Children[^1];
        var step = direction switch
        {
            NavigationDirection.Left or NavigationDirection.Up or NavigationDirection.Previous => -1,
            NavigationDirection.Right or NavigationDirection.Down or NavigationDirection.Next => 1,
            _ => 0,
        };
        if (step == 0)
            return null;
        var current = from is Control control ? Children.IndexOf(control) : -1;
        var index = current + step;
        if (wrap)
            index = (index + Children.Count) % Children.Count;
        return index >= 0 && index < Children.Count ? Children[index] : null;
    }
}
