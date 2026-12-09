using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal sealed class InspectionArtifacts(string directory)
{
    private readonly Dictionary<Control, int> identities = new(ReferenceEqualityComparer.Instance);

    internal int Identity(Control control)
    {
        if (!identities.TryGetValue(control, out var value))
        {
            value = identities.Count + 1;
            identities.Add(control, value);
        }
        return value;
    }

    internal string Save(Window window, string name)
    {
        Directory.CreateDirectory(directory);
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No rendered frame.");
        var path = Path.Combine(directory, name + ".png");
        frame.Save(path, new PngBitmapEncoderOptions());
        return path;
    }

    internal object Snapshot(Window window) =>
        new
        {
            clientSize = new[] { window.ClientSize.Width, window.ClientSize.Height },
            window.RenderScaling,
            focus = window.FocusManager?.GetFocusedElement() is Control focused
                ? new
                {
                    instance = Identity(focused),
                    type = focused.GetType().Name,
                    focused.Name,
                    accessibleName = InspectionInput.AccessibleName(focused),
                }
                : null,
            controls = window
                .GetVisualDescendants()
                .OfType<Control>()
                .Where(Include)
                .Select(control => new
                {
                    instance = Identity(control),
                    type = control.GetType().Name,
                    control.Name,
                    accessibleName = InspectionInput.AccessibleName(control),
                    dataContextType = control.DataContext?.GetType().FullName,
                    bounds = Bounds(control, window),
                    control.IsEffectivelyVisible,
                    control.IsEffectivelyEnabled,
                    control.IsFocused,
                    control.IsKeyboardFocusWithin,
                    typography = control is TextBlock text ? Font(text) : null,
                })
                .ToArray(),
        };

    private static bool Include(Control control) =>
        control.GetType().Assembly == typeof(Field).Assembly
        || control is TextBlock
        || (control.Name is not null && control is TemplatedControl);

    private static double[]? Bounds(Control control, Window window)
    {
        var point = control.TranslatePoint(default, window);
        return point is null ? null : [point.Value.X, point.Value.Y, control.Bounds.Width, control.Bounds.Height];
    }

    private static object Font(TextBlock text)
    {
        FontManager.Current.TryGetGlyphTypeface(new Typeface(text.FontFamily, weight: text.FontWeight), out var face);
        return new
        {
            requested = text.FontFamily.ToString(),
            resolved = face?.FamilyName,
            text.FontSize,
            weight = text.FontWeight.ToString(),
            text.LineHeight,
            text.Text,
            shapedRuns = text
                .TextLayout.TextLines.SelectMany(line => line.TextRuns)
                .OfType<ShapedTextRun>()
                .Select(run => new
                {
                    text = run.Text.ToString(),
                    family = run.ShapedBuffer.GlyphTypeface.FamilyName,
                    weight = run.ShapedBuffer.GlyphTypeface.Weight.ToString(),
                })
                .ToArray(),
        };
    }
}
