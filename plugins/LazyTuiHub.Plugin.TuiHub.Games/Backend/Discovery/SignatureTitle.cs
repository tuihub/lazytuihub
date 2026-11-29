using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed partial record SignatureTitle(
    string Kind,
    string? Path = null,
    string? Pointer = null,
    int? Line = null,
    string? Section = null,
    string? Key = null
)
{
    public (string? Title, string? Source) Read(SignatureDirectory directory, string? stem)
    {
        if (
            Kind is not ("json" or "line" or "ini" or "html-title")
            || Path is null
            || (stem is null && Path.Contains("{stem}", StringComparison.Ordinal))
        )
            return default;
        foreach (var file in directory.Matches(Path, stem).OfType<FileInfo>())
        {
            var text = Kind switch
            {
                "json" => ReadJson(file),
                "line" when Line is > 0 => File.ReadLines(file.FullName).Skip(Line.Value - 1).FirstOrDefault(),
                "ini" => ReadIni(file),
                "html-title" => ReadHtml(file),
                _ => null,
            };
            if (!string.IsNullOrWhiteSpace(text))
                return (text.Trim(), directory.Relative(file));
        }
        return default;
    }

    private string? ReadJson(FileInfo file)
    {
        if (Pointer is null || (Pointer.Length > 0 && !Pointer.StartsWith('/')))
            return null;
        try
        {
            using var input = file.OpenRead();
            using var json = JsonDocument.Parse(input);
            var node = json.RootElement;
            foreach (var part in Pointer.Split('/').Skip(1))
            {
                var key = part.Replace("~1", "/", StringComparison.Ordinal)
                    .Replace("~0", "~", StringComparison.Ordinal);
                if (node.ValueKind == JsonValueKind.Object && node.TryGetProperty(key, out var child))
                    node = child;
                else if (
                    node.ValueKind == JsonValueKind.Array
                    && int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                    && (key.Length == 1 || !key.StartsWith('0'))
                    && index < node.GetArrayLength()
                )
                    node = node[index];
                else
                    return null;
            }
            return node.ValueKind == JsonValueKind.String ? node.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private string? ReadIni(FileInfo file)
    {
        var inSection = false;
        foreach (var raw in File.ReadLines(file.FullName))
        {
            var line = raw.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
                inSection = line[1..^1].Equals(Section, StringComparison.OrdinalIgnoreCase);
            else if (
                inSection
                && line.IndexOf('=') is var split
                && split > 0
                && line[..split].Trim().Equals(Key, StringComparison.OrdinalIgnoreCase)
            )
                return line[(split + 1)..];
        }
        return null;
    }

    private static string? ReadHtml(FileInfo file)
    {
        const int htmlHeadBytes = 64 * 1024;
        using var input = file.OpenRead();
        var head = new byte[Math.Min(input.Length, htmlHeadBytes)];
        var length = input.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        var match = TitleTag().Match(Encoding.UTF8.GetString(head, 0, length));
        return match.Success ? WebUtility.HtmlDecode(match.Groups["text"].Value) : null;
    }

    [GeneratedRegex(
        @"<title\s*>(?<text>[^<]*)</title\s*>",
        RegexOptions.IgnoreCase
            | RegexOptions.CultureInvariant
            | RegexOptions.NonBacktracking
            | RegexOptions.ExplicitCapture
    )]
    private static partial Regex TitleTag();
}
