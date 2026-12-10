using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

/// <summary>Temporarily isolates an in-tree overlay with bidirectional slide/fade motion without replacing caller bindings.</summary>
internal sealed class ScaffoldOverlaySession
{
    private enum Phase
    {
        Opening,
        Open,
        Closed,
    }

    internal static void Update(
        ref ScaffoldOverlaySession? session,
        bool visible,
        Control overlay,
        Control surface,
        Control? scrim = null,
        double direction = 1,
        bool hideOverlayOnClose = true
    )
    {
        if (!visible)
            End(ref session, animateClose: hideOverlayOnClose, hideOverlayOnClose: hideOverlayOnClose);
        else if (session is null && TopLevel.GetTopLevel(overlay) is not null)
        {
            var opening = new ScaffoldOverlaySession(overlay, surface, scrim, direction);
            session = opening;
            opening.Open();
        }
        else
            session?.EnsureFocus();
    }

    internal static void End(
        ref ScaffoldOverlaySession? session,
        bool animateClose = false,
        bool hideOverlayOnClose = false
    )
    {
        var closing = session;
        session = null;
        closing?.Close(animateClose, hideOverlayOnClose);
    }

    private readonly List<IDisposable> disabled = [];
    private readonly Control overlay;
    private readonly Control surface;
    private readonly Control? scrim;
    private readonly double direction;
    private readonly Control? previousFocus;
    private Phase phase = Phase.Opening;

    private ScaffoldOverlaySession(Control overlay, Control surface, Control? scrim, double direction)
    {
        this.overlay = overlay;
        this.surface = surface;
        this.scrim = scrim;
        this.direction = direction;
        previousFocus = ScaffoldParts.Focused(overlay);
    }

    private void Open()
    {
        surface.Focusable = true;
        surface.IsTabStop = false;
        KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
        if (overlay.GetVisualParent() is { } parent)
        {
            foreach (
                var sibling in parent
                    .GetVisualChildren()
                    .OfType<Control>()
                    .Where(control => control != overlay)
                    .ToArray()
            )
            {
                var disabledSibling = sibling.SetValue(
                    InputElement.IsEnabledProperty,
                    false,
                    BindingPriority.Animation
                )!;
                if (phase == Phase.Closed)
                {
                    disabledSibling.Dispose();
                    return;
                }
                disabled.Add(disabledSibling);
            }
        }
        phase = Phase.Open;
        overlay.AddHandler(InputElement.LostFocusEvent, FocusLost, RoutingStrategies.Bubble, handledEventsToo: true);
        ScaffoldAnimator.AnimateOverlayOpen(overlay, surface, scrim, direction);
        Dispatcher.UIThread.Post(
            () =>
            {
                if (phase == Phase.Open && overlay.IsEffectivelyVisible)
                    ScaffoldParts.FocusFirst(surface);
            },
            DispatcherPriority.Loaded
        );
    }

    private void Close(bool animateClose, bool hideOverlay)
    {
        if (phase == Phase.Closed)
            return;
        phase = Phase.Closed;
        overlay.RemoveHandler(InputElement.LostFocusEvent, FocusLost);
        foreach (var value in disabled.AsEnumerable().Reverse())
            value.Dispose();
        disabled.Clear();
        if (TopLevel.GetTopLevel(overlay) is not null)
            ScaffoldParts.RestoreFocus(previousFocus);
        if (animateClose && hideOverlay)
            ScaffoldAnimator.AnimateOverlayClose(overlay, surface, scrim, direction);
        else
        {
            ScaffoldAnimator.Cancel(overlay);
            surface.RenderTransform = null;
            surface.Opacity = 1;
            if (scrim is not null)
                scrim.Opacity = 0;
            if (hideOverlay)
            {
                overlay.IsHitTestVisible = false;
                overlay.IsVisible = false;
            }
        }
    }

    private void EnsureFocus()
    {
        if (phase != Phase.Open || !overlay.IsEffectivelyVisible || !surface.IsEffectivelyEnabled)
            return;
        var focused = ScaffoldParts.Focused(overlay);
        if (focused is not { IsEffectivelyEnabled: true, IsEffectivelyVisible: true })
            ScaffoldParts.FocusFirst(surface);
    }

    private void FocusLost(object? sender, RoutedEventArgs e)
    {
        if (phase == Phase.Open)
            Dispatcher.UIThread.Post(EnsureFocus, DispatcherPriority.Loaded);
    }
}
