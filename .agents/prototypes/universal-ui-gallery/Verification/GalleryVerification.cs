using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi.Gallery.Catalog;
using LazyTuiHub.UniversalUi.Gallery.Navigation;

namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal static class GalleryVerification
{
    private const double CompactWidth = 390;
    private const double MediumWidth = 720;
    private const double ExpandedWidth = 1024;
    private const double LargeWidth = 1280;
    private const double WidthRoundingTolerance = 1;
    private static readonly double[] Widths = [CompactWidth, MediumWidth, ExpandedWidth, LargeWidth];
    private static readonly ThemeVariant[] Themes = [ThemeVariant.Light, ThemeVariant.Dark];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    internal static async Task<int> RunAsync(GalleryOptions options)
    {
        var output = Path.GetFullPath(
            options.Output
                ?? Path.Combine(".local", "universal-ui-gallery", "prd", options.Design.ToString().ToLowerInvariant())
        );
        Directory.CreateDirectory(output);
        await using var session = HeadlessUnitTestSession.StartNew(typeof(Program));
        return await session.Dispatch(
            async () =>
            {
                var app = (GalleryApp)Application.Current!;
                var window = app.CreateWindow(options);
                var model = (GalleryViewModel)window.DataContext!;
                var artifacts = new InspectionArtifacts(output);
                var results = new List<EntryInspection>();
                IReadOnlyList<VerificationCheck> startupChecks = [];
                string? fatalError = null;
                try
                {
                    window.Show();
                    await InspectionInput.RenderAsync();
                    window.UpdateLayout();
                    artifacts.Save(window, "00-cold-start");
                    startupChecks = await ColdStartInspection.RunAsync(window, model, options, artifacts);
                    var entries = model
                        .Entries.Where(entry =>
                            !entry.IsCategory
                            && (
                                options.Component is null
                                || string.Equals(entry.Id, options.Component, StringComparison.Ordinal)
                            )
                        )
                        .ToArray();
                    foreach (var entry in entries)
                        await InspectEntryAsync(window, model, entry, artifacts, results);
                }
                catch (Exception failure)
                {
                    fatalError = failure.ToString();
                    Console.WriteLine(fatalError);
                }
                finally
                {
                    window.Close();
                }
                var report = Path.Combine(output, "verification.json");
                await File.WriteAllTextAsync(
                    report,
                    JsonSerializer.Serialize(
                        new
                        {
                            requestedDesign = options.Design.ToString(),
                            resolvedDesign = UniversalStyles.ResolveDesign(options.Design).ToString(),
                            startedBy = "A fresh process with UniversalStyles.CreateTheme; one real GalleryWindow; live color theme and actual window widths; actual pointer/keyboard component actions",
                            backend = "Avalonia.Headless; platform/assistive-technology certification is separate",
                            textInput = "Committed text via KeyTextInput; this driver does not exercise native OS IME preedit",
                            hostOs = RuntimeInformation.OSDescription,
                            avalonia = typeof(Window).Assembly.GetName().Version?.ToString(),
                            libraryBuild = typeof(Field).Assembly.ManifestModule.ModuleVersionId,
                            galleryBuild = typeof(Program).Assembly.ManifestModule.ModuleVersionId,
                            selectAllGesture = app.PlatformSettings!.HotkeyConfiguration.SelectAll[0]
                                .ToString(null, CultureInfo.InvariantCulture),
                            startupChecks,
                            fatalError,
                            results,
                        },
                        JsonOptions
                    )
                );
                Console.WriteLine(report);
                return
                    fatalError is null
                    && startupChecks.All(check => check.Passed)
                    && results.All(result => result.Passed)
                    ? 0
                    : 1;
            },
            CancellationToken.None
        );
    }

    private static async Task InspectEntryAsync(
        Window window,
        GalleryViewModel model,
        GalleryEntry entry,
        InspectionArtifacts artifacts,
        List<EntryInspection> results
    )
    {
        model.SelectedEntry = entry;
        await InspectionInput.RenderAsync();
        window.UpdateLayout();
        var mountedReferences = new Dictionary<string, Control>(StringComparer.Ordinal);
        foreach (var theme in Themes)
        {
            await SelectThemeAsync(window, theme);
            foreach (var width in Widths)
            {
                var checks = new List<VerificationCheck>();
                string? image = null;
                object? evidence = null;
                string? error = null;
                try
                {
                    await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(window, WidthLabel(width)));
                    window.UpdateLayout();
                    checks.Add(
                        new(
                            "Actual client width",
                            Math.Abs(window.ClientSize.Width - width) < WidthRoundingTolerance,
                            width,
                            window.ClientSize.Width
                        )
                    );
                    checks.Add(
                        new(
                            "Live theme",
                            window.ActualThemeVariant == theme,
                            theme.ToString(),
                            window.ActualThemeVariant.ToString()
                        )
                    );
                    await ComponentInteractions.PrepareAsync(window, entry);
                    VerifyMountedIdentity(window, mountedReferences, checks);
                    image = artifacts.Save(window, theme + "-" + width + "-" + entry.Id);
                    evidence = artifacts.Snapshot(window);
                    await ComponentInteractions.RunAsync(
                        window,
                        entry,
                        artifacts,
                        theme + "-" + width + "-" + entry.Id,
                        checks
                    );
                    if (checks.Any(check => !check.Passed))
                    {
                        image = artifacts.Save(window, theme + "-" + width + "-" + entry.Id + "-check-failure");
                        evidence = artifacts.Snapshot(window);
                    }
                }
                catch (Exception failure)
                {
                    error = failure.ToString();
                    try
                    {
                        image = artifacts.Save(window, theme + "-" + width + "-" + entry.Id + "-failure");
                        evidence = artifacts.Snapshot(window);
                    }
                    catch (InvalidOperationException captureFailure)
                    {
                        error += Environment.NewLine + captureFailure;
                    }
                }
                if (error is not null)
                    Console.WriteLine(entry.Id + " " + theme + " " + width + ": " + error);
                foreach (var check in checks.Where(check => !check.Passed))
                    Console.WriteLine(
                        entry.Id + " " + theme + " " + width + ": FAILED " + check.Name + " actual=" + check.Actual
                    );
                results.Add(
                    new(
                        entry.Id,
                        theme.ToString(),
                        width,
                        error is null && checks.All(check => check.Passed),
                        image,
                        checks,
                        evidence,
                        error
                    )
                );
            }
        }
        Console.WriteLine(
            entry.Id + ": " + results.TakeLast(Themes.Length * Widths.Length).Count(result => result.Passed) + "/8"
        );
    }

    private static void VerifyMountedIdentity(
        Window window,
        Dictionary<string, Control> references,
        List<VerificationCheck> checks
    )
    {
        var specimen = InspectionInput.Named<ContentControl>(window, "GallerySpecimen");
        var declaredView = specimen.GetVisualDescendants().OfType<UserControl>().First();
        foreach (
            var control in specimen
                .GetVisualDescendants()
                .OfType<Control>()
                .Where(control =>
                    control.Name is not null
                    && ReferenceEquals(declaredView.FindControl<Control>(control.Name), control)
                )
        )
        {
            var key = control.GetType().Name + ":" + control.Name;
            if (references.TryGetValue(key, out var previous))
                checks.Add(new("Mounted control survives theme/width: " + key, ReferenceEquals(previous, control)));
            else
                references.Add(key, control);
        }
        foreach (var field in specimen.GetVisualDescendants().OfType<TokenField>())
        {
            var editor = field.GetVisualDescendants().OfType<TextBox>().Single();
            var key = "TokenField editor: " + field.Name;
            if (references.TryGetValue(key, out var previous))
                checks.Add(new("Editor survives theme/width: " + key, ReferenceEquals(previous, editor)));
            else
                references.Add(key, editor);
        }
    }

    private static async Task SelectThemeAsync(Window window, ThemeVariant theme)
    {
        var combo = InspectionInput.Named<ComboBox>(window, "GalleryTheme");
        await InspectionInput.ClickAsync(combo);
        InspectionInput.Press(window, Avalonia.Input.Key.Home);
        if (theme == ThemeVariant.Dark)
            InspectionInput.Press(window, Avalonia.Input.Key.Down);
        InspectionInput.Press(window, Avalonia.Input.Key.Enter);
        await InspectionInput.RenderAsync();
    }

    private static string WidthLabel(double width) =>
        width switch
        {
            CompactWidth => "390 Compact",
            MediumWidth => "720 Medium",
            ExpandedWidth => "1024 Expanded",
            _ => "1280 Large",
        };
}
