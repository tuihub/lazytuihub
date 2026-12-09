using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Input;

namespace LazyTuiHub.UniversalUi;

internal sealed class ConfirmationOwnerScope
{
    private static readonly ConditionalWeakTable<Window, ConfirmationOwnerScope> Owners = new();
    private readonly List<(Control Surface, IDisposable? Disabled)> sessions = [];
    private IDisposable? disabledContent;
    private Control? originalFocus;

    internal static ConfirmationOwnerScope For(Window owner) =>
        Owners.GetValue(owner, _ => new ConfirmationOwnerScope());

    internal bool IsTop(Control surface) => sessions.Count > 0 && sessions[^1].Surface == surface;

    internal void Push(Control surface, ContentPresenter presenter, Control? previousFocus)
    {
        if (sessions.Count == 0)
        {
            originalFocus = previousFocus;
            disabledContent = presenter.SetValue(InputElement.IsEnabledProperty, false, BindingPriority.Animation);
        }
        else
        {
            var previous = sessions[^1];
            sessions[^1] = (
                previous.Surface,
                previous.Surface.SetValue(InputElement.IsEnabledProperty, false, BindingPriority.Animation)
            );
        }
        sessions.Add((surface, null));
    }

    internal Control? Remove(Control surface, Control? previousFocus)
    {
        var index = sessions.FindIndex(item => item.Surface == surface);
        var wasTop = index == sessions.Count - 1;
        sessions[index].Disabled?.Dispose();
        sessions.RemoveAt(index);
        if (sessions.Count == 0)
        {
            disabledContent?.Dispose();
            disabledContent = null;
            previousFocus = originalFocus;
            originalFocus = null;
        }
        else if (wasTop)
        {
            var previous = sessions[^1];
            previous.Disabled?.Dispose();
            sessions[^1] = (previous.Surface, null);
        }
        return wasTop ? previousFocus : null;
    }
}
