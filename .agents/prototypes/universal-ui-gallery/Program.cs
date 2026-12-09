using Avalonia;
using Avalonia.Headless;
using LazyTuiHub.UniversalUi.Gallery.Catalog;
using LazyTuiHub.UniversalUi.Gallery.Verification;

namespace LazyTuiHub.UniversalUi.Gallery;

internal static class Program
{
    private const int UsageError = 2;
    internal static GalleryOptions Options { get; private set; } = GalleryOptions.Parse([]);

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            Options = GalleryOptions.Parse(args);
            if (Options.Help)
            {
                Console.WriteLine(
                    "Universal UI Gallery: --design automatic|fluent|macos|material --theme system|light|dark --width <DIP> --component <id> --reduced-motion --list --verify --output <directory>"
                );
                return 0;
            }
            if (Options.List)
            {
                foreach (var entry in GalleryCatalog.Definitions)
                    Console.WriteLine($"{entry.Id}: {entry.Group} / {entry.Title}");
                return 0;
            }
            if (Options.Verify)
                return GalleryVerification.RunAsync(Options).GetAwaiter().GetResult();
            return AppBuilder
                .Configure<GalleryApp>()
                .UsePlatformDetect()
                .LogToTrace()
                .StartWithClassicDesktopLifetime(args);
        }
        catch (ArgumentException error)
        {
            Console.Error.WriteLine(error.Message);
            Console.Error.WriteLine("Use --help for gallery arguments.");
            return UsageError;
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure<GalleryApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
