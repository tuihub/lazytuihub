using Avalonia;
using Avalonia.Layout;

namespace LazyTuiHub.UniversalUi;

/// <summary>A horizontal UniformGridLayout that measures auto-height cells at their filled column width.</summary>
/// <remarks>In horizontal Fill mode the layout owns MinItemHeight, deriving rows from the first item. Other stretch modes retain the base layout behavior.</remarks>
public sealed class AutoHeightGridLayout : UniformGridLayout
{
    public AutoHeightGridLayout()
    {
        ItemsStretch = UniformGridLayoutItemsStretch.Fill;
        MaximumRowsOrColumns = int.MaxValue;
    }

    protected override Size MeasureOverride(VirtualizingLayoutContext context, Size availableSize)
    {
        if (
            context.ItemCount > 0
            && Orientation == Orientation.Horizontal
            && ItemsStretch == UniformGridLayoutItemsStretch.Fill
            && double.IsFinite(availableSize.Width)
            && double.IsFinite(MinItemWidth)
            && MinItemWidth > 0
        )
        {
            var columns = Math.Min(
                Math.Max(1, MaximumRowsOrColumns),
                Math.Max(1, (int)(availableSize.Width / (MinItemWidth + MinColumnSpacing)))
            );
            var usedWidth = columns * (MinItemWidth + MinColumnSpacing) - MinColumnSpacing;
            var cellWidth = MinItemWidth + (int)((availableSize.Width - usedWidth) / columns);
            var first = context.GetOrCreateElementAt(
                0,
                ElementRealizationOptions.ForceCreate | ElementRealizationOptions.SuppressAutoRecycle
            );
            try
            {
                first.Measure(new Size(cellWidth, double.PositiveInfinity));
                MinItemHeight = first.DesiredSize.Height;
            }
            finally
            {
                context.RecycleElement(first);
            }
        }
        return base.MeasureOverride(context, availableSize);
    }
}
