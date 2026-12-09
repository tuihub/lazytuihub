using Avalonia.Controls;

namespace AvaloniaUniversal.Host.Designs;

internal static class ControlLayout
{
    internal static T WithChildren<T>(this T panel, IEnumerable<Control> children)
        where T : Panel
    {
        foreach (var child in children)
            panel.Children.Add(child);
        return panel;
    }

    internal static T InColumn<T>(this T control, int column)
        where T : Control
    {
        Grid.SetColumn(control, column);
        return control;
    }
}
