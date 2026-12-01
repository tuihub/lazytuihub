using System.Runtime.CompilerServices;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery;

internal static class Specimen
{
    public static UiComponentSection Show(
        string title,
        UiComponent[] content,
        bool Horizontal = false,
        bool Resizable = false,
        string? description = null,
        UiComponent[]? controls = null,
        int[]? widths = null,
        int? startWidth = null,
        bool showsSpacing = false,
        bool previewPanel = false,
        [CallerArgumentExpression(nameof(content))] string source = ""
    )
    {
        var lines = source.Trim().Split('\n');
        var indent = lines
            .Skip(1)
            .Where(line => line.Length > 0)
            .Select(line => line.Length - line.TrimStart().Length)
            .DefaultIfEmpty()
            .Min();
        var code = string.Join(
                '\n',
                lines.Take(1).Concat(lines.Skip(1).Select(line => line[Math.Min(indent, line.Length)..]))
            )
            .Trim();
        return new(
            title,
            content,
            Horizontal,
            Resizable,
            Description: description,
            Controls: controls,
            Usage: new(code),
            Widths: widths,
            StartWidth: startWidth,
            ShowsSpacing: showsSpacing,
            PreviewPanel: previewPanel
        );
    }
}
