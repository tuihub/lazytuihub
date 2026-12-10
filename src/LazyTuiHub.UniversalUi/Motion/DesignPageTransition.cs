using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace LazyTuiHub.UniversalUi;

/// <summary>Design-aware page transition for module and view switches that respects <see cref="UniversalMotion.Reduced"/>.</summary>
internal sealed class DesignPageTransition : IPageTransition
{
    private const double FluentEntranceOffset = 14;
    private const double MaterialEntranceOffset = 8;
    private const double DefaultDurationMs = 180;
    private static readonly Easing FallbackEasing = new CubicEaseOut();

    public async Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        if (to is null || UniversalMotion.Reduced || cancellationToken.IsCancellationRequested)
        {
            if (from is not null)
                from.IsVisible = false;
            if (to is not null)
            {
                to.IsVisible = true;
                to.Opacity = 1;
            }
            return;
        }
        var duration = ResolveDuration(to);
        if (duration <= TimeSpan.Zero)
        {
            if (from is not null)
                from.IsVisible = false;
            to.IsVisible = true;
            to.Opacity = 1;
            return;
        }
        var design = UniversalStyles.TryGetDesign(to, out var active) ? active : UniversalDesign.Fluent;
        var easing = ResolveEasing(to);
        var offsetY = design switch
        {
            UniversalDesign.Fluent => FluentEntranceOffset,
            UniversalDesign.Material => MaterialEntranceOffset,
            _ => 0d,
        };
        if (from is not null)
            from.IsVisible = false;
        to.IsVisible = true;
        var animation = new Animation
        {
            Duration = duration,
            Easing = easing,
            FillMode = FillMode.None,
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0d),
                    Setters =
                    {
                        new Setter(Visual.OpacityProperty, 0d),
                        new Setter(TranslateTransform.YProperty, offsetY),
                    },
                },
                new KeyFrame
                {
                    Cue = new Cue(1d),
                    Setters = { new Setter(Visual.OpacityProperty, 1d), new Setter(TranslateTransform.YProperty, 0d) },
                },
            },
        };
        try
        {
            await animation.RunAsync(to, cancellationToken);
        }
        finally
        {
            to.Opacity = 1;
            to.RenderTransform = null;
        }
    }

    private static TimeSpan ResolveDuration(StyledElement target) =>
        target.TryFindResource("UniversalMotion.Duration", out var value) && value is TimeSpan duration
            ? duration
            : TimeSpan.FromMilliseconds(DefaultDurationMs);

    private static Easing ResolveEasing(StyledElement target) =>
        target.TryFindResource("UniversalMotion.Easing", out var value) && value is Easing easing
            ? easing
            : FallbackEasing;
}
