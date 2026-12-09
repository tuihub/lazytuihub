using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using AvaloniaUniversal.Measurement;

namespace AvaloniaUniversal.Host;

internal static class Program
{
    internal static string Design { get; private set; } = "fluent";
    internal static bool Semantic { get; private set; } = true;
    internal static string? NativeProbeOutput { get; private set; }
    internal static Task<int>? NativeProbeTask { get; set; }

    [STAThread]
    private static int Main(string[] args)
    {
        Design = Option(args, "--design") ?? "fluent";
        Semantic = !string.Equals(Option(args, "--mode"), "direct", StringComparison.Ordinal);
        NativeProbeOutput = Option(args, "--native-probe");
        HostInteraction.Configure(Option(args, "--host"));
        if (args.Contains("--verify", StringComparer.Ordinal))
            return VerifyAsync(
                    Option(args, "--output") ?? ".local/avalonia-universal",
                    Option(args, "--theme"),
                    Option(args, "--width"),
                    args.Contains("--composition", StringComparer.Ordinal),
                    args.Contains("--deletion-target", StringComparer.Ordinal),
                    args.Contains("--host-axes", StringComparer.Ordinal),
                    args.Contains("--host-keys", StringComparer.Ordinal)
                )
                .GetAwaiter()
                .GetResult();
        var exitCode = AppBuilder
            .Configure<ProbeApp>()
            .UsePlatformDetect()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
        return NativeProbeTask?.GetAwaiter().GetResult() ?? exitCode;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure<ProbeApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    private static async Task<int> VerifyAsync(
        string output,
        string? theme,
        string? width,
        bool composition,
        bool deletionTarget,
        bool hostAxes,
        bool hostKeys
    )
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(Program));
        return await session.Dispatch(
            async () =>
            {
                var failed = false;
                if (hostAxes || hostKeys)
                {
                    var specimen = new ExperimentWindow(Design, Semantic);
                    specimen.Show();
                    var results = await HostSemanticsProbe.RunAsync(
                        specimen,
                        Path.GetFullPath(Path.Combine(output, hostAxes ? "host-axes" : "host-keys")),
                        switchDesigns: hostAxes
                    );
                    foreach (var result in results)
                        Console.WriteLine(JsonSerializer.Serialize(result));
                    specimen.Close();
                    return results.All(result => result.Passed) ? 0 : 1;
                }
                if (deletionTarget)
                {
                    var specimen = new ExperimentWindow(Design, Semantic);
                    specimen.Show();
                    var mode = Semantic ? "semantic" : "direct";
                    var result = await DeletionTargetProbe.RunAsync(
                        specimen,
                        Design,
                        mode,
                        Path.GetFullPath(Path.Combine(output, Design + "-" + mode))
                    );
                    Console.WriteLine(JsonSerializer.Serialize(result));
                    specimen.Close();
                    return result.Passed ? 0 : 1;
                }
                if (composition)
                {
                    var specimen = new ExperimentWindow(Design, Semantic);
                    specimen.Show();
                    var result = await CompositionProbe.RunAsync(
                        specimen,
                        Path.GetFullPath(Path.Combine(output, "composition"))
                    );
                    Console.WriteLine(JsonSerializer.Serialize(result));
                    specimen.Close();
                    return result.Passed ? 0 : 1;
                }
                var variants = theme switch
                {
                    "light" => new[] { ThemeVariant.Light },
                    "dark" => new[] { ThemeVariant.Dark },
                    _ => [ThemeVariant.Light, ThemeVariant.Dark],
                };
                var widths = width is null
                    ? new[] { 1040d, 430d }
                    : [double.Parse(width, System.Globalization.CultureInfo.InvariantCulture)];
                foreach (var variant in variants)
                {
                    foreach (var windowWidth in widths)
                    {
                        Application.Current!.RequestedThemeVariant = variant;
                        var window = new ExperimentWindow(Design, Semantic) { Width = windowWidth };
                        var scenario = $"{(Semantic ? "semantic" : "direct")}-{variant}-{windowWidth}";
                        window.Show();
                        var result = await SceneDriver.DriveSceneAsync(
                            window,
                            window.SearchModel,
                            Design,
                            scenario,
                            Path.GetFullPath(Path.Combine(output, Design, scenario)),
                            () => DialogWindow.Current
                        );
                        Console.WriteLine(JsonSerializer.Serialize(result));
                        failed |= !result.Passed;
                        window.Close();
                    }
                }
                return failed ? 1 : 0;
            },
            CancellationToken.None
        );
    }

    private static string? Option(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
