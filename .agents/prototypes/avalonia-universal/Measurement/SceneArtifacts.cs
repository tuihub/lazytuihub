using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using AvaloniaUniversal.Host;
using AvaloniaUniversal.Sample;

namespace AvaloniaUniversal.Measurement;

internal sealed class SceneArtifacts(
    Window owner,
    PageModel model,
    string design,
    string variant,
    string outputDirectory
)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };
    private static readonly TimeSpan FrameBudget = TimeSpan.FromSeconds(5);
    private readonly List<object> checks = [];
    private readonly List<object> input = [];
    private readonly List<string> steps = [];
    private readonly Dictionary<Control, int> identities = new(ReferenceEqualityComparer.Instance);
    private readonly DateTimeOffset started = DateTimeOffset.UtcNow;
    private bool passed = true;

    public void Check(string name, bool condition, object? expected = null, object? actual = null)
    {
        passed &= condition;
        checks.Add(
            new
            {
                name,
                passed = condition,
                expected,
                actual,
            }
        );
    }

    public void Trace(string action, TopLevel root, Control? target = null) =>
        input.Add(
            new
            {
                action,
                target = target?.Name,
                atUtc = DateTimeOffset.UtcNow,
                focused = Focus(root),
                model.SearchText,
                model.TagText,
            }
        );

    public async Task CaptureAsync(string step, Window? dialog, CancellationToken token)
    {
        Directory.CreateDirectory(outputDirectory);
        steps.Add(step);
        await CaptureRootAsync(owner, step, token);
        if (dialog is not null)
            await CaptureRootAsync(dialog, step + "-dialog", token);
    }

    public async Task<SceneResult> FinishAsync(Exception? error, CancellationToken token)
    {
        passed &= error is null;
        Directory.CreateDirectory(outputDirectory);
        var result = new SceneResult(design, variant, passed, outputDirectory, checks.Count, error?.ToString());
        var report = new
        {
            result,
            startedUtc = started,
            finishedUtc = DateTimeOffset.UtcNow,
            source = "Avalonia.Headless pointer/key event injection and CaptureRenderedFrame",
            hostOs = RuntimeInformation.OSDescription,
            interactionHost = HostInteraction.Name,
            simulatedHost = HostInteraction.IsSimulated,
            simulatedScope = "Application confirmation cancel aliases; platform backend and standard control behavior remain actual OS",
            runtime = Environment.Version.ToString(),
            avalonia = typeof(Window).Assembly.GetName().Version?.ToString(),
            hostBuild = typeof(SceneArtifacts).Assembly.ManifestModule.ModuleVersionId,
            sampleBuild = typeof(PageModel).Assembly.ManifestModule.ModuleVersionId,
            actualClientSize = new[] { owner.ClientSize.Width, owner.ClientSize.Height },
            owner.RenderScaling,
            visualAssessment = "Pending independent design review of the captured images",
            steps,
            checks,
            input,
        };
        await File.WriteAllTextAsync(
            Path.Combine(outputDirectory, "measurement.json"),
            JsonSerializer.Serialize(report, JsonOptions),
            token
        );
        return result;
    }

    internal async Task CaptureRootAsync(TopLevel root, string name, CancellationToken token)
    {
        var (png, width, height, settled) = await FrameAsync(root, token);
        await File.WriteAllBytesAsync(Path.Combine(outputDirectory, name + ".png"), png, token);
        Check(name + ": rendered frame settled", settled, true, settled);
        var controls = root.GetVisualDescendants()
            .OfType<Control>()
            .Where(control => control.IsEffectivelyVisible)
            .Select(control => new
            {
                instance = Identity(control),
                type = control.GetType().FullName,
                control.Name,
                accessibleName = AutomationProperties.GetName(control),
                automationId = AutomationProperties.GetAutomationId(control),
                automation = Automation(control),
                bounds = Bounds(control, root),
                control.IsEffectivelyEnabled,
                control.IsFocused,
                control.IsKeyboardFocusWithin,
                control.Focusable,
                control.Opacity,
                text = Text(control),
                isDefault = control is Button button ? (bool?)button.IsDefault : null,
                isCancel = control is Button cancel ? (bool?)cancel.IsCancel : null,
                typography = Typography(control),
                background = control is Border border ? border.Background?.ToString() : null,
                classes = control.Classes.ToArray(),
            })
            .ToArray();
        var snapshot = new
        {
            name,
            design,
            variant,
            interactionHost = HostInteraction.Name,
            simulatedHost = HostInteraction.IsSimulated,
            atUtc = DateTimeOffset.UtcNow,
            clientSize = new[] { root.ClientSize.Width, root.ClientSize.Height },
            root.RenderScaling,
            pixels = new[] { width, height },
            settled,
            focus = Focus(root),
            data = new
            {
                model.SearchText,
                model.TagText,
                tags = model.Tags.ToArray(),
                items = model.Items.Select(item => item.Id).ToArray(),
                visible = model.VisibleItems.Select(item => item.Id).ToArray(),
                selected = model.SelectedItem?.Id,
                model.ResultSummary,
            },
            controls,
        };
        await File.WriteAllTextAsync(
            Path.Combine(outputDirectory, name + ".json"),
            JsonSerializer.Serialize(snapshot, JsonOptions),
            token
        );
    }

    private int Identity(Control control)
    {
        if (!identities.TryGetValue(control, out var id))
        {
            id = identities.Count + 1;
            identities.Add(control, id);
        }
        return id;
    }

    private object? Focus(TopLevel root)
    {
        if (root.FocusManager?.GetFocusedElement() is not Control control)
            return null;
        return new
        {
            instance = Identity(control),
            control.Name,
            type = control.GetType().FullName,
        };
    }

    private static double[]? Bounds(Control control, TopLevel root)
    {
        var position = control.TranslatePoint(default, root);
        return position is null
            ? null
            : [position.Value.X, position.Value.Y, control.Bounds.Width, control.Bounds.Height];
    }

    private static string? Text(Control control) =>
        control switch
        {
            TextBlock text => text.Text,
            TextBox editor => editor.Text,
            ContentControl { Content: string content } => content,
            _ => null,
        };

    private static object? Automation(Control control)
    {
        var peer = ControlAutomationPeer.CreatePeerForElement(control);
        return peer is null
            ? null
            : new
            {
                role = peer.GetAutomationControlType().ToString(),
                name = peer.GetName(),
                live = peer.GetLiveSetting().ToString(),
            };
    }

    private static object? Typography(Control control) =>
        control switch
        {
            TextBlock text => Font(text.FontFamily, text.FontSize, text.FontWeight, text.Foreground),
            TemplatedControl item => Font(item.FontFamily, item.FontSize, item.FontWeight, item.Foreground),
            _ => null,
        };

    private static object Font(FontFamily family, double size, FontWeight weight, IBrush? foreground)
    {
        FontManager.Current.TryGetGlyphTypeface(new Typeface(family, weight: weight), out var face);
        return new
        {
            requestedFamily = family.ToString(),
            resolvedFamily = face?.FamilyName,
            size,
            weight = weight.ToString(),
            foreground = foreground?.ToString(),
        };
    }

    private static async Task<(byte[] Png, int Width, int Height, bool Settled)> FrameAsync(
        TopLevel root,
        CancellationToken token
    )
    {
        byte[] previous = [];
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            root.UpdateLayout();
            using var frame = root.CaptureRenderedFrame()
                ?? throw new InvalidOperationException("The displayed root did not yield a rendered frame.");
            using var stream = new MemoryStream();
            frame.Save(stream, new PngBitmapEncoderOptions());
            var current = stream.ToArray();
            var settled = current.AsSpan().SequenceEqual(previous);
            if (settled || Stopwatch.GetElapsedTime(started) >= FrameBudget)
                return (current, frame.PixelSize.Width, frame.PixelSize.Height, settled);
            previous = current;
            await Task.Delay(16, token);
        }
    }
}
