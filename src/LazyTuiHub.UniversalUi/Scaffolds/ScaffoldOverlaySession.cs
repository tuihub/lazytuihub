using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

/// <summary>Temporarily isolates an in-tree overlay without replacing the caller's enabled bindings.</summary>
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
        double direction = 1
    )
    {
        if (!visible)
            End(ref session);
        else if (session is null && TopLevel.GetTopLevel(overlay) is not null)
        {
            var opening = new ScaffoldOverlaySession(overlay, surface);
            session = opening;
            opening.Open(direction);
        }
        else
            session?.EnsureFocus();
    }

    internal static void End(ref ScaffoldOverlaySession? session)
    {
        var closing = session;
        session = null;
        closing?.Close();
    }

    private readonly List<IDisposable> disabled = [];
    private readonly Control overlay;
    private readonly Control surface;
    private readonly Control? previousFocus;
    private Action? finishReveal;
    private Phase phase = Phase.Opening;

    private ScaffoldOverlaySession(Control overlay, Control surface)
    {
        this.overlay = overlay;
        this.surface = surface;
        previousFocus = ScaffoldParts.Focused(overlay);
    }

    private void Open(double direction)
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
        Dispatcher.UIThread.Post(
            () =>
            {
                if (phase == Phase.Open && overlay.IsEffectivelyVisible)
                {
                    finishReveal = UniversalMotion.Reveal(surface, direction);
                    ScaffoldParts.FocusFirst(surface);
                }
            },
            DispatcherPriority.Loaded
        );
    }

    private void Close()
    {
        if (phase == Phase.Closed)
            return;
        phase = Phase.Closed;
        overlay.RemoveHandler(InputElement.LostFocusEvent, FocusLost);
        finishReveal?.Invoke();
        foreach (var value in disabled.AsEnumerable().Reverse())
            value.Dispose();
        disabled.Clear();
        if (TopLevel.GetTopLevel(overlay) is not null)
            ScaffoldParts.RestoreFocus(previousFocus);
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
