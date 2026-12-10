using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;

namespace LazyTuiHub.UniversalUi;

/// <summary>Interruptible frame-driven animations for scaffold sidebars, overlay drawers, disclosures and pushed panes.</summary>
internal static class ScaffoldAnimator
{
    private const string EntranceDurationKey = "UniversalMotion.Duration";
    private const string ExitDurationKey = "UniversalMotion.ExitDuration";
    private const string FastDurationKey = "UniversalMotion.FastDuration";
    private const double MinSlideDistance = 48;
    private const double DefaultEntranceDurationMs = 200;
    private const double DefaultExitDurationMs = 160;
    private const double DefaultFastDurationMs = 120;
    private const double Epsilon = 0.5;
    private const double PushOffset = 32;
    private const double PopOffset = -20;
    private const double ChevronExpandedAngle = 90;

    private static readonly ConditionalWeakTable<Control, ActiveRun> Runs = new();
    private static readonly ConditionalWeakTable<Control, ActiveRun> ChevronRuns = new();
    private static readonly Easing FallbackEasing = new CubicEaseOut();

    internal static void AnimateOverlayOpen(Control layer, Control surface, Control? scrim, double direction)
    {
        Cancel(layer);
        layer.IsVisible = true;
        layer.IsHitTestVisible = true;
        var window = TopLevel.GetTopLevel(layer);
        if (UniversalMotion.Reduced || window is null)
        {
            ResetOverlay(surface, scrim, open: true);
            return;
        }
        var distance = ResolveSlideDistance(surface) * direction;
        var startX = ReadTranslateX(surface, distance);
        var startOpacity = scrim?.Opacity ?? 0;
        if (Math.Abs(startX) < Epsilon)
            startX = distance;
        var translation = EnsureTranslate(surface, startX);
        if (scrim is not null)
            scrim.Opacity = startOpacity;
        var duration = ResolveDuration(layer, EntranceDurationKey, DefaultEntranceDurationMs);
        var easing = ResolveEasing(layer);
        Start(
            Runs,
            layer,
            window,
            duration,
            easing,
            progress =>
            {
                translation.X = startX * (1 - progress);
                if (scrim is not null)
                    scrim.Opacity = startOpacity + (1 - startOpacity) * progress;
            },
            () => ResetOverlay(surface, scrim, open: true)
        );
    }

    internal static void AnimateOverlayClose(
        Control layer,
        Control surface,
        Control? scrim,
        double direction,
        Action? onCompleted = null
    )
    {
        Cancel(layer);
        layer.IsHitTestVisible = false;
        var window = TopLevel.GetTopLevel(layer);
        if (!layer.IsVisible || UniversalMotion.Reduced || window is null)
        {
            layer.IsVisible = false;
            ResetOverlay(surface, scrim, open: false);
            onCompleted?.Invoke();
            return;
        }
        var targetX = ResolveSlideDistance(surface) * direction;
        var startX = ReadTranslateX(surface, 0);
        var startOpacity = scrim?.Opacity ?? 1;
        var translation = EnsureTranslate(surface, startX);
        var duration = ResolveDuration(layer, ExitDurationKey, DefaultExitDurationMs);
        var easing = ResolveEasing(layer);
        Start(
            Runs,
            layer,
            window,
            duration,
            easing,
            progress =>
            {
                translation.X = startX + (targetX - startX) * progress;
                if (scrim is not null)
                    scrim.Opacity = startOpacity * (1 - progress);
            },
            () =>
            {
                layer.IsVisible = false;
                ResetOverlay(surface, scrim, open: false);
                onCompleted?.Invoke();
            }
        );
    }

    internal static bool AnimateInlineWidth(Control pane, double targetWidth, bool animate, Action? onCompleted = null)
    {
        Cancel(pane);
        var target = Math.Max(0, targetWidth);
        double current = 0;
        if (pane.IsVisible)
            current = double.IsFinite(pane.Width) ? pane.Width : pane.Bounds.Width;
        var window = TopLevel.GetTopLevel(pane);
        if (!animate || UniversalMotion.Reduced || window is null || Math.Abs(current - target) < Epsilon)
        {
            pane.Width = target;
            pane.IsVisible = target > 0;
            pane.IsHitTestVisible = target > 0;
            onCompleted?.Invoke();
            return false;
        }
        var opening = target > current;
        var key = opening ? EntranceDurationKey : ExitDurationKey;
        var fallbackMs = opening ? DefaultEntranceDurationMs : DefaultExitDurationMs;
        var duration = ResolveDuration(pane, key, fallbackMs);
        if (duration <= TimeSpan.Zero)
        {
            pane.Width = target;
            pane.IsVisible = target > 0;
            pane.IsHitTestVisible = target > 0;
            onCompleted?.Invoke();
            return false;
        }
        pane.IsVisible = true;
        pane.IsHitTestVisible = target > 0;
        pane.Width = current;
        var easing = ResolveEasing(pane);
        Start(
            Runs,
            pane,
            window,
            duration,
            easing,
            progress => pane.Width = current + (target - current) * progress,
            () =>
            {
                pane.Width = target;
                pane.IsVisible = target > 0;
                pane.IsHitTestVisible = target > 0;
                onCompleted?.Invoke();
            }
        );
        return true;
    }

    internal static void AnimateDisclosure(Control container, Control? chevron, bool expanded, bool animate)
    {
        Cancel(container);
        AnimateChevron(chevron, expanded, animate);
        var window = TopLevel.GetTopLevel(container);
        if (!animate || UniversalMotion.Reduced || window is null)
        {
            container.IsVisible = expanded;
            container.Opacity = expanded ? 1 : 0;
            container.MaxHeight = double.PositiveInfinity;
            return;
        }
        if (expanded)
        {
            container.IsVisible = true;
            container.MaxHeight = double.PositiveInfinity;
            var width = container.Bounds.Width > 0 ? container.Bounds.Width : ResolveParentWidth(container);
            container.Measure(new Size(width, double.PositiveInfinity));
            var targetHeight = container.DesiredSize.Height;
            if (targetHeight <= Epsilon)
            {
                container.Opacity = 1;
                return;
            }
            var startHeight = container.Bounds.Height;
            var startOpacity = container.Opacity < 1 ? container.Opacity : 0;
            container.MaxHeight = startHeight;
            container.Opacity = startOpacity;
            var duration = ResolveDuration(container, EntranceDurationKey, DefaultEntranceDurationMs);
            var easing = ResolveEasing(container);
            Start(
                Runs,
                container,
                window,
                duration,
                easing,
                progress =>
                {
                    container.MaxHeight = startHeight + (targetHeight - startHeight) * progress;
                    container.Opacity = startOpacity + (1 - startOpacity) * progress;
                },
                () =>
                {
                    container.MaxHeight = double.PositiveInfinity;
                    container.Opacity = 1;
                }
            );
        }
        else
        {
            var startHeight = container.Bounds.Height;
            if (!container.IsVisible || startHeight <= Epsilon)
            {
                container.IsVisible = false;
                container.MaxHeight = double.PositiveInfinity;
                container.Opacity = 0;
                return;
            }
            var startOpacity = container.Opacity;
            container.MaxHeight = startHeight;
            var duration = ResolveDuration(container, ExitDurationKey, DefaultExitDurationMs);
            var easing = ResolveEasing(container);
            Start(
                Runs,
                container,
                window,
                duration,
                easing,
                progress =>
                {
                    container.MaxHeight = startHeight * (1 - progress);
                    container.Opacity = startOpacity * (1 - progress);
                },
                () =>
                {
                    container.IsVisible = false;
                    container.MaxHeight = double.PositiveInfinity;
                    container.Opacity = 0;
                }
            );
        }
    }

    internal static void AnimatePushTransition(Control target, bool forward)
    {
        Cancel(target);
        var window = TopLevel.GetTopLevel(target);
        if (UniversalMotion.Reduced || window is null || !target.IsVisible)
        {
            target.Opacity = 1;
            target.RenderTransform = null;
            return;
        }
        var distance = forward ? PushOffset : PopOffset;
        var translation = EnsureTranslate(target, distance);
        target.Opacity = 0;
        var duration = ResolveDuration(target, EntranceDurationKey, DefaultEntranceDurationMs);
        var easing = ResolveEasing(target);
        Start(
            Runs,
            target,
            window,
            duration,
            easing,
            progress =>
            {
                translation.X = distance * (1 - progress);
                target.Opacity = progress;
            },
            () =>
            {
                target.Opacity = 1;
                target.RenderTransform = null;
            }
        );
    }

    internal static void Cancel(Control target)
    {
        if (Runs.TryGetValue(target, out var existing))
        {
            existing.Stop();
            Runs.Remove(target);
        }
    }

    private static void AnimateChevron(Control? chevron, bool expanded, bool animate)
    {
        if (chevron is null)
            return;
        if (ChevronRuns.TryGetValue(chevron, out var existing))
        {
            existing.Stop();
            ChevronRuns.Remove(chevron);
        }
        var targetAngle = expanded ? ChevronExpandedAngle : 0;
        var window = TopLevel.GetTopLevel(chevron);
        if (!animate || UniversalMotion.Reduced || window is null)
        {
            chevron.RenderTransform = expanded ? new RotateTransform(targetAngle) : null;
            return;
        }
        var startAngle = chevron.RenderTransform is RotateTransform rotate ? rotate.Angle : 0;
        if (Math.Abs(startAngle - targetAngle) < Epsilon)
            return;
        var transform = chevron.RenderTransform as RotateTransform ?? new RotateTransform(startAngle);
        chevron.RenderTransformOrigin = RelativePoint.Center;
        chevron.RenderTransform = transform;
        var duration = ResolveDuration(chevron, FastDurationKey, DefaultFastDurationMs);
        var easing = ResolveEasing(chevron);
        Start(
            ChevronRuns,
            chevron,
            window,
            duration,
            easing,
            progress => transform.Angle = startAngle + (targetAngle - startAngle) * progress,
            () => chevron.RenderTransform = expanded ? new RotateTransform(targetAngle) : null
        );
    }

    private static void Start(
        ConditionalWeakTable<Control, ActiveRun> table,
        Control key,
        TopLevel window,
        TimeSpan duration,
        Easing easing,
        Action<double> step,
        Action finish
    )
    {
        if (duration <= TimeSpan.Zero)
        {
            finish();
            return;
        }
        var run = new ActiveRun();
        table.AddOrUpdate(key, run);
        TimeSpan? started = null;
        window.RequestAnimationFrame(Frame);

        void Frame(TimeSpan now)
        {
            if (run.Cancelled)
                return;
            started ??= now;
            var elapsed = now - started.Value;
            if (UniversalMotion.Reduced || elapsed >= duration || TopLevel.GetTopLevel(key) is null)
            {
                run.Cancelled = true;
                table.Remove(key);
                finish();
                return;
            }
            var progress = easing.Ease(Math.Clamp(elapsed / duration, 0, 1));
            step(progress);
            window.RequestAnimationFrame(Frame);
        }
    }

    private static void ResetOverlay(Control surface, Control? scrim, bool open)
    {
        surface.Opacity = 1;
        surface.RenderTransform = null;
        if (scrim is not null)
            scrim.Opacity = open ? 1 : 0;
    }

    private static double ResolveSlideDistance(Control surface)
    {
        if (double.IsFinite(surface.Width) && surface.Width > MinSlideDistance)
            return surface.Width;
        if (surface.Bounds.Width > MinSlideDistance)
            return surface.Bounds.Width;
        const double fallbackDistance = 240;
        return fallbackDistance;
    }

    private static double ResolveParentWidth(Control control)
    {
        const double fallbackWidth = 220;
        return control.Parent is Control parent && parent.Bounds.Width > 0 ? parent.Bounds.Width : fallbackWidth;
    }

    private static double ReadTranslateX(Control control, double fallback) =>
        control.RenderTransform is TranslateTransform transform ? transform.X : fallback;

    private static TranslateTransform EnsureTranslate(Control control, double initialX)
    {
        if (control.RenderTransform is TranslateTransform existing)
        {
            existing.X = initialX;
            return existing;
        }
        var transform = new TranslateTransform(initialX, 0);
        control.RenderTransform = transform;
        return transform;
    }

    private static TimeSpan ResolveDuration(StyledElement element, string key, double fallbackMs) =>
        element.TryFindResource(key, out var value) && value is TimeSpan duration
            ? duration
            : TimeSpan.FromMilliseconds(fallbackMs);

    private static Easing ResolveEasing(StyledElement element) =>
        element.TryFindResource("UniversalMotion.Easing", out var value) && value is Easing easing
            ? easing
            : FallbackEasing;

    private sealed class ActiveRun
    {
        internal bool Cancelled { get; set; }

        internal void Stop() => Cancelled = true;
    }
}
