using System.Globalization;
using Avalonia.Styling;

namespace LazyTuiHub.UniversalUi.Gallery;

internal sealed record GalleryOptions(
    AppearanceDesignOption Design,
    ThemeVariant Theme,
    double Width,
    string? Component,
    bool Verify,
    bool List,
    bool Help,
    bool ReducedMotion,
    string? Output
)
{
    private const double DefaultWidth = 1280;

    internal static GalleryOptions Parse(string[] args)
    {
        var design = AppearanceDesignOption.Automatic;
        var theme = ThemeVariant.Default;
        var width = DefaultWidth;
        string? component = null;
        string? output = null;
        var verify = false;
        var list = false;
        var help = false;
        var reduced = false;
        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--":
                    break;
                case "--help":
                case "-h":
                    help = true;
                    break;
                case "--verify":
                    verify = true;
                    break;
                case "--list":
                    list = true;
                    break;
                case "--reduced-motion":
                    reduced = true;
                    break;
                case "--design":
                    if (!Enum.TryParse(Next(args, ref index), true, out design) || !Enum.IsDefined(design))
                        throw new ArgumentException(
                            "Choose --design automatic, fluent, macos or material.",
                            nameof(args)
                        );
                    break;
                case "--theme":
                    theme = Next(args, ref index).ToLowerInvariant() switch
                    {
                        "light" => ThemeVariant.Light,
                        "dark" => ThemeVariant.Dark,
                        "system" => ThemeVariant.Default,
                        _ => throw new ArgumentException("Choose --theme light, dark or system.", nameof(args)),
                    };
                    break;
                case "--width":
                    if (
                        !double.TryParse(
                            Next(args, ref index),
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out width
                        )
                        || !double.IsFinite(width)
                        || width <= 0
                    )
                        throw new ArgumentException("--width needs a positive DIP width.", nameof(args));
                    break;
                case "--component":
                    component = Next(args, ref index);
                    break;
                case "--output":
                    output = Next(args, ref index);
                    break;
                default:
                    throw new ArgumentException("Unknown argument: " + args[index], nameof(args));
            }
        }
        return new(design, theme, width, component, verify, list, help, reduced, output);
    }

    private static string Next(string[] args, ref int index) =>
        ++index < args.Length
            ? args[index]
            : throw new ArgumentException("An argument value is missing.", nameof(args));
}
