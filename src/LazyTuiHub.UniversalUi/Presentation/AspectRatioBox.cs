using Avalonia;
using Avalonia.Controls;

namespace LazyTuiHub.UniversalUi;

/// <summary>Keeps its child at a width-to-height ratio, including while an image has no decoded content.</summary>
public sealed class AspectRatioBox : Decorator
{
    private const double PosterRatio = 2d / 3;
    private const double CenterFraction = 0.5;
    public static readonly StyledProperty<double> RatioProperty = AvaloniaProperty.Register<AspectRatioBox, double>(
        nameof(Ratio),
        PosterRatio,
        validate: value => double.IsFinite(value) && value > 0
    );

    static AspectRatioBox() => AffectsMeasure<AspectRatioBox>(RatioProperty);

    public double Ratio
    {
        get => GetValue(RatioProperty);
        set => SetValue(RatioProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is null)
            return default;
        if (!double.IsFinite(availableSize.Width) && !double.IsFinite(availableSize.Height))
        {
            Child.Measure(availableSize);
            var width = Math.Max(Child.DesiredSize.Width, Child.DesiredSize.Height * Ratio);
            return new Size(width, width / Ratio);
        }
        var size = Fit(availableSize);
        Child.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = Fit(finalSize);
        Child?.Arrange(
            new Rect(
                (finalSize.Width - size.Width) * CenterFraction,
                (finalSize.Height - size.Height) * CenterFraction,
                size.Width,
                size.Height
            )
        );
        return finalSize;
    }

    private Size Fit(Size available)
    {
        var width = Math.Min(available.Width, available.Height * Ratio);
        return new Size(width, width / Ratio);
    }
}
