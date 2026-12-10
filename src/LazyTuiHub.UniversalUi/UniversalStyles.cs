using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Devolutions.AvaloniaTheme.MacOS;
using FluentAvalonia.Styling;

namespace LazyTuiHub.UniversalUi;

public sealed class UniversalStyles : Styles
{
    private const string DesignResource = "UniversalUi.Design";

    public UniversalDesign Design { get; }

    public UniversalStyles(UniversalDesign design)
    {
        Design = design;
        Resources = UniversalResources.Create(design);
        Resources[DesignResource] = design;
        Include("Themes/Typography.axaml");
        Include("Themes/Controls.axaml");
        Include($"Themes/{design}.axaml");
        Include($"Actions/Themes/{design}.axaml");
        Include("Inputs/Themes/Shared.axaml");
        Include("Presentation/Themes/Shared.axaml");
        if (design == UniversalDesign.Material)
            Include("Presentation/Themes/Material.axaml");
        Include("Navigation/Themes/Shared.axaml");
        Include("CommandBars/Themes/Shared.axaml");
        Include($"Selection/Themes/{design}.axaml");
        Include("Scaffolds/Themes/Shared.axaml");
        if (design == UniversalDesign.Material)
            Include("Scaffolds/Themes/Material.axaml");
        Include("Feedback/Themes/Shared.axaml");
        if (design == UniversalDesign.Fluent)
            Include("Feedback/Themes/Fluent.axaml");
    }

    public static Styles CreateTheme(UniversalDesign design) =>
        new() { CreateBaseTheme(design), new UniversalStyles(design) };

    public static UniversalDesign ResolveDesign(AppearanceDesignOption option) =>
        option switch
        {
            AppearanceDesignOption.Automatic => ResolveAutomaticDesign(),
            AppearanceDesignOption.Fluent => UniversalDesign.Fluent,
            AppearanceDesignOption.MacOS => UniversalDesign.MacOS,
            AppearanceDesignOption.Material => UniversalDesign.Material,
            _ => throw new ArgumentOutOfRangeException(nameof(option)),
        };

    private static UniversalDesign ResolveAutomaticDesign()
    {
        if (OperatingSystem.IsMacOS())
            return UniversalDesign.MacOS;
        return OperatingSystem.IsAndroid() ? UniversalDesign.Material : UniversalDesign.Fluent;
    }

    private void Include(string path)
    {
        var source = new Uri($"avares://LazyTuiHub.UniversalUi/{path}");
        Add(new StyleInclude(source) { Source = source });
    }

    public static UniversalDesign GetDesign(StyledElement element) =>
        TryGetDesign(element, out var design)
            ? design
            : throw new InvalidOperationException(
                "Install UniversalStyles in the application's styles before using Universal UI components."
            );

    public static bool TryGetDesign(StyledElement element, out UniversalDesign design)
    {
        if (element.TryFindResource(DesignResource, out var resource) && resource is UniversalDesign value)
        {
            design = value;
            return true;
        }
        design = default;
        return false;
    }

    private static Styles CreateBaseTheme(UniversalDesign design) =>
        design switch
        {
            UniversalDesign.Fluent => new Styles
            {
                new Avalonia.Themes.Fluent.FluentTheme(),
                new FluentAvaloniaTheme { PreferSystemTheme = false },
            },
            UniversalDesign.MacOS => CreateMacTheme(),
            UniversalDesign.Material => new CCSWE.Avalonia.Material.MaterialTheme(),
            _ => throw new ArgumentOutOfRangeException(nameof(design)),
        };

    private static DevolutionsMacOsTheme CreateMacTheme()
    {
        var theme = new DevolutionsMacOsTheme();
        theme.BeginInit();
        theme.EndInit();
        return theme;
    }
}
