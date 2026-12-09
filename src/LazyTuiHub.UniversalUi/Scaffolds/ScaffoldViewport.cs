using Avalonia;
using Avalonia.Controls;

namespace LazyTuiHub.UniversalUi;

internal static class ScaffoldViewport
{
    internal const double MediumWidth = 600;
    internal const double ExpandedWidth = 840;
    internal const double LargeWidth = 1200;

    internal static void Observe(Control owner, Action<WindowSizeClass> changed)
    {
        TopLevel? topLevel = null;
        owner.AttachedToVisualTree += Attached;
        owner.DetachedFromVisualTree += Detached;

        void Attached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            topLevel = TopLevel.GetTopLevel(owner);
            if (topLevel is not null)
                topLevel.PropertyChanged += WindowChanged;
            Update();
        }

        void Detached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            if (topLevel is not null)
                topLevel.PropertyChanged -= WindowChanged;
            topLevel = null;
        }

        void WindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == TopLevel.ClientSizeProperty)
                Update();
        }

        void Update() =>
            changed(
                (topLevel?.ClientSize.Width ?? owner.Bounds.Width) switch
                {
                    < MediumWidth => WindowSizeClass.Compact,
                    < ExpandedWidth => WindowSizeClass.Medium,
                    < LargeWidth => WindowSizeClass.Expanded,
                    _ => WindowSizeClass.Large,
                }
            );
    }
}
