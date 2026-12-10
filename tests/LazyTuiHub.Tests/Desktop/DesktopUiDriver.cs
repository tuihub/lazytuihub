using System.Diagnostics;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace LazyTuiHub.Tests;

internal sealed class DesktopUiDriver(Window window, CancellationToken token)
{
    public Window Window { get; } = window;

    public static T Named<T>(Control root, string name)
        where T : Control =>
        Assert.Single(root.GetSelfAndVisualDescendants().OfType<T>(), control =>
            control.IsEffectivelyVisible
            && control.Bounds.Width > 0
            && control.Bounds.Height > 0
            && ControlAutomationPeer.CreatePeerForElement(control).GetName() == name
        );

    public async Task ResizeAsync(double width, double height)
    {
        Window.Width = width;
        Window.Height = height;
        await SettleAsync();
    }

    public async Task ClickAsync(Control target)
    {
        target.BringIntoView();
        var root = TopLevel.GetTopLevel(target)!;
        var started = Stopwatch.GetTimestamp();
        const double settleDistance = 0.5;
        Point center;
        Point? previousCenter = null;
        while (true)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            root.UpdateLayout();
            center = target.TranslatePoint(new(target.Bounds.Width / 2, target.Bounds.Height / 2), root)!.Value;
            var hit = root.InputHitTest(center) as Visual;
            var hittable =
                target.IsEffectivelyEnabled
                && target.IsEffectivelyVisible
                && hit?.GetSelfAndVisualAncestors().Contains(target) == true;
            if (hittable && previousCenter is { } prev && Point.Distance(prev, center) < settleDistance)
                break;
            previousCenter = hittable ? center : null;
            Assert.True(
                Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(5),
                $"{target.Name ?? target.GetType().Name} never became hittable at {center}; hit={hit?.GetType().Name}:{(hit as Control)?.Name}, bounds={target.Bounds}, root={root.ClientSize}."
            );
            await Task.Delay(16, token);
        }
        root.MouseMove(center);
        root.MouseDown(center, MouseButton.Left);
        root.MouseUp(center, MouseButton.Left);
        await SettleAsync();
    }

    public async Task TypeAsync(TextBox target, string text)
    {
        await ClickAsync(target);
        target.SelectAll();
        TopLevel.GetTopLevel(target)!.KeyTextInput(text);
        await SettleAsync();
    }

    public async Task KeyAsync(TopLevel root, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        root.KeyPress(key, modifiers, PhysicalKey.None, null);
        root.KeyRelease(key, modifiers, PhysicalKey.None, null);
        await SettleAsync();
    }

    public async Task SettleAsync()
    {
        Window.UpdateLayout();
        await Task.Delay(16, token);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background, token);
        Window.UpdateLayout();
    }

    public async Task UntilAsync(Func<bool> completed, string description)
    {
        var started = Stopwatch.GetTimestamp();
        while (!completed())
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(5), description);
            await Task.Delay(16, token);
            await SettleAsync();
        }
    }

    public async Task CaptureAsync(string name, TopLevel? root = null)
    {
        var directory = Environment.GetEnvironmentVariable("LAZYTUIHUB_UI_ARTIFACTS");
        if (string.IsNullOrEmpty(directory))
            return;
        Directory.CreateDirectory(directory);
        await File.WriteAllBytesAsync(
            Path.Combine(directory, name + ".png"),
            await CaptureFrameAsync(root ?? Window),
            token
        );
    }

    public async Task<byte[]> CaptureFrameAsync(TopLevel root)
    {
        await SettleAsync();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        root.UpdateLayout();
        using var frame = root.CaptureRenderedFrame();
        Assert.NotNull(frame);
        using var image = new MemoryStream();
        frame.Save(image, new PngBitmapEncoderOptions());
        return image.ToArray();
    }
}
