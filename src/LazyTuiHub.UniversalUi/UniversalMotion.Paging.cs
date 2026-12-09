using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;

namespace LazyTuiHub.UniversalUi;

public static partial class UniversalMotion
{
    private static readonly ConditionalWeakTable<ScrollViewer, PageAnimation> Paging = new();

    /// <summary>Moves one viewport using the design's motion. Repeated pages replace the current page animation.</summary>
    [SuppressMessage(
        "Reliability",
        "CA2000",
        Justification = "The viewer's paging scope owns the session; completion disposes it and replacement, pointer input or unloading cancels it."
    )]
    public static void Page(ScrollViewer viewer, bool backwards = false)
    {
        CancelPage(viewer);
        var from = viewer.Offset;
        var to = new Vector(
            from.X,
            Math.Clamp(
                from.Y + viewer.Viewport.Height * (backwards ? -1 : 1),
                0,
                Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height)
            )
        );
        if (from == to)
            return;
        var duration = (TimeSpan)viewer.FindResource("UniversalMotion.Duration")!;
        if (
            Reduced
            || duration <= TimeSpan.Zero
            || !viewer.IsEffectivelyVisible
            || TopLevel.GetTopLevel(viewer) is null
        )
        {
            viewer.SetCurrentValue(ScrollViewer.OffsetProperty, to);
            return;
        }
        var animation = new Animation
        {
            Duration = duration,
            Easing = (Easing)viewer.FindResource("UniversalMotion.Easing")!,
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(ScrollViewer.OffsetProperty, from) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(ScrollViewer.OffsetProperty, to) } },
            },
        };
        var paging = new PageAnimation(viewer, to);
        Paging.Add(viewer, paging);
        try
        {
            paging.Start(animation);
        }
        catch
        {
            paging.Dispose();
            throw;
        }
    }

    /// <summary>Stops a page animation at its current position, for example before displaying another document.</summary>
    public static void CancelPage(ScrollViewer viewer)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        Dispatcher.UIThread.VerifyAccess();
        if (Paging.TryGetValue(viewer, out var paging))
            paging.Cancel();
    }

    private sealed class PageAnimation(ScrollViewer viewer, Vector destination) : IDisposable
    {
        private readonly CancellationTokenSource stopping = new();
        private Task? playback;

        public void Start(Animation animation)
        {
            viewer.DetachedFromVisualTree += Detached;
            viewer.AddHandler(
                InputElement.PointerPressedEvent,
                Interrupt,
                RoutingStrategies.Tunnel,
                handledEventsToo: true
            );
            viewer.AddHandler(
                InputElement.PointerWheelChangedEvent,
                Interrupt,
                RoutingStrategies.Tunnel,
                handledEventsToo: true
            );
            playback = animation.RunAsync(viewer, stopping.Token);
            _ = CompleteAsync(playback);
        }

        public void Cancel()
        {
            if (stopping.IsCancellationRequested)
                return;
            var current = viewer.Offset;
            stopping.Cancel();
            viewer.SetCurrentValue(ScrollViewer.OffsetProperty, current);
            Detach();
        }

        private void Detached(object? sender, VisualTreeAttachmentEventArgs e) => Cancel();

        private void Interrupt(object? sender, RoutedEventArgs e) => Cancel();

        public void Dispose()
        {
            if (playback is { IsCompleted: false })
                Cancel();
            Detach();
            stopping.Dispose();
        }

        private void Detach()
        {
            viewer.DetachedFromVisualTree -= Detached;
            viewer.RemoveHandler(InputElement.PointerPressedEvent, Interrupt);
            viewer.RemoveHandler(InputElement.PointerWheelChangedEvent, Interrupt);
            if (Paging.TryGetValue(viewer, out var current) && ReferenceEquals(current, this))
                Paging.Remove(viewer);
        }

        private async Task CompleteAsync(Task animation)
        {
            try
            {
                await animation;
                if (!stopping.IsCancellationRequested)
                    viewer.SetCurrentValue(ScrollViewer.OffsetProperty, destination);
            }
            finally
            {
                Dispose();
            }
        }
    }
}
