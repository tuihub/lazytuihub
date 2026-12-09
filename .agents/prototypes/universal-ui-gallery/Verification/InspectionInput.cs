using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal static class InspectionInput
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);

    internal static T Named<T>(Control root, string name)
        where T : Control =>
        root.GetVisualDescendants()
            .OfType<T>()
            .Single(control => string.Equals(control.Name, name, StringComparison.Ordinal));

    internal static string? AccessibleName(Control control)
    {
        var explicitName = AutomationProperties.GetName(control);
        return string.IsNullOrEmpty(explicitName)
            ? ControlAutomationPeer.CreatePeerForElement(control).GetName()
            : explicitName;
    }

    internal static T Accessible<T>(Control root, string name)
        where T : Control =>
        root.GetVisualDescendants()
            .OfType<T>()
            .FirstOrDefault(control =>
                control.IsEffectivelyVisible && string.Equals(AccessibleName(control), name, StringComparison.Ordinal)
            )
        ?? throw new InvalidOperationException("No visible " + typeof(T).Name + " with accessible name: " + name);

    internal static async Task ClickAsync(Control target)
    {
        target.BringIntoView();
        await RenderAsync();
        var root = TopLevel.GetTopLevel(target)
            ?? throw new InvalidOperationException("The input target is not mounted.");
        var point = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), root)
            ?? throw new InvalidOperationException("The input target has no position.");
        if (root.InputHitTest(point) is not Visual hit || !hit.GetSelfAndVisualAncestors().Contains(target))
            throw new InvalidOperationException(
                "The target is not hittable: " + (target.Name ?? AccessibleName(target))
            );
        root.MouseMove(point);
        root.MouseDown(point, MouseButton.Left);
        root.MouseUp(point, MouseButton.Left);
        await RenderAsync();
    }

    internal static async Task ActivateAsync(Window window, Control target)
    {
        target.BringIntoView();
        await RenderAsync();
        if (!target.Focus(NavigationMethod.Tab))
            throw new InvalidOperationException("Cannot focus: " + target.Name);
        Press(window, Key.Space);
        await RenderAsync();
    }

    internal static async Task TypeAsync(Window window, TextBox editor, string value)
    {
        editor.BringIntoView();
        await RenderAsync();
        if (!editor.Focus(NavigationMethod.Tab))
            throw new InvalidOperationException("Cannot focus editor: " + editor.Name);
        var selectAll = Application.Current!.PlatformSettings!.HotkeyConfiguration.SelectAll[0];
        Press(window, selectAll.Key, (RawInputModifiers)selectAll.KeyModifiers);
        if (value.Length == 0)
            Press(window, Key.Back);
        else
            window.KeyTextInput(value);
        await RenderAsync();
    }

    internal static void Press(TopLevel window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, PhysicalKey.None, null);
        window.KeyRelease(key, modifiers, PhysicalKey.None, null);
    }

    internal static async Task RenderAsync()
    {
        await Task.Delay(TimeSpan.FromMilliseconds(80));
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }

    internal static async Task WaitAsync(Func<bool> predicate, string description)
    {
        var start = Stopwatch.GetTimestamp();
        while (!predicate())
        {
            if (Stopwatch.GetElapsedTime(start) >= Timeout)
                throw new TimeoutException(description);
            await RenderAsync();
        }
    }
}
