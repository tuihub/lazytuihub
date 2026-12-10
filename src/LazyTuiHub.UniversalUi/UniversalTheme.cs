using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace LazyTuiHub.UniversalUi;

/// <summary>Read-only semantic theme snapshot for custom controls and escape-hatch plugin rendering.</summary>
public sealed class UniversalTheme
{
    private const double DefaultControlRadius = 4;
    private const double DefaultCardRadius = 8;
    private const double DefaultControlHeight = 32;
    private const double DefaultSpaceXs = 4;
    private const double DefaultSpaceSm = 8;
    private const double DefaultSpaceMd = 12;
    private const double DefaultSpaceLg = 16;
    private const double DefaultSpaceXl = 24;
    private const double DefaultPageVerticalPadding = 20;
    private readonly StyledElement source;

    private UniversalTheme(StyledElement source, UniversalDesign design)
    {
        this.source = source;
        Design = design;
    }

    public UniversalDesign Design { get; }

    public bool IsDark => source.ActualThemeVariant == ThemeVariant.Dark;

    public IBrush WindowBackground => Brush("UniversalWindowBackground");
    public IBrush CanvasBackground => Brush("UniversalCanvasBackground");
    public IBrush SurfaceBrush => Brush("UniversalSurfaceBrush");
    public IBrush ElevatedBrush => Brush("UniversalElevatedBrush");
    public IBrush DividerBrush => Brush("UniversalDividerBrush");
    public IBrush PrimaryForeground => Brush("UniversalPrimaryForeground");
    public IBrush SecondaryForeground => Brush("UniversalSecondaryForeground");
    public IBrush AccentBrush => Brush("UniversalAccentBrush");
    public IBrush HoverBrush => Brush("UniversalHoverBrush");
    public IBrush SelectionBrush => Brush("UniversalSelectionBrush");
    public IBrush SelectedForeground => Brush("UniversalSelectedForeground");
    public IBrush SuccessBrush => Brush("UniversalSuccessBrush");
    public IBrush WarningBrush => Brush("UniversalWarningBrush");
    public IBrush DangerBrush => Brush("UniversalDangerBrush");

    public CornerRadius ControlRadius => Resource("UniversalControlRadius", new CornerRadius(DefaultControlRadius));
    public CornerRadius CardRadius => Resource("UniversalCardRadius", new CornerRadius(DefaultCardRadius));
    public double ControlHeight => Resource("UniversalControlHeight", DefaultControlHeight);
    public double SpaceXs => Resource("UniversalSpaceXs", DefaultSpaceXs);
    public double SpaceSm => Resource("UniversalSpaceSm", DefaultSpaceSm);
    public double SpaceMd => Resource("UniversalSpaceMd", DefaultSpaceMd);
    public double SpaceLg => Resource("UniversalSpaceLg", DefaultSpaceLg);
    public double SpaceXl => Resource("UniversalSpaceXl", DefaultSpaceXl);
    public Thickness PagePadding =>
        Resource("UniversalPagePadding", new Thickness(DefaultSpaceXl, DefaultPageVerticalPadding));
    public Thickness CardPadding => Resource("UniversalCardPadding", new Thickness(DefaultSpaceLg));

    public static UniversalTheme Of(StyledElement element) => new(element, UniversalStyles.GetDesign(element));

    public static bool TryGet(StyledElement element, out UniversalTheme? theme)
    {
        if (UniversalStyles.TryGetDesign(element, out var design))
        {
            theme = new(element, design);
            return true;
        }
        theme = null;
        return false;
    }

    private IBrush Brush(string key) => Resource<IBrush>(key, Brushes.Transparent);

    private T Resource<T>(string key, T fallback) =>
        source.TryFindResource(key, source.ActualThemeVariant, out var value) && value is T typed ? typed : fallback;
}
