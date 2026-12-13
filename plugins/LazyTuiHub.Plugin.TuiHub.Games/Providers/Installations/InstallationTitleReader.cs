using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LazyTuiHub.Plugin.TuiHub.Games;

public static partial class InstallationTitleReader
{
    private const int HtmlHeadBytes = 64 * 1024;

    public static string? ReadJsonPointer(FileInfo file, string jsonPointer)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(jsonPointer);
        if (jsonPointer.Length > 0 && !jsonPointer.StartsWith('/'))
            return null;
        try
        {
            using var input = file.OpenRead();
            using var json = JsonDocument.Parse(input);
            var node = json.RootElement;
            foreach (var part in jsonPointer.Split('/').Skip(1))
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
            var text = node.ValueKind == JsonValueKind.String ? node.GetString() : null;
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string? ReadLine(FileInfo file, int lineNumber)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lineNumber, 0);
        var text = File.ReadLines(file.FullName).Skip(lineNumber - 1).FirstOrDefault();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    public static string? ReadIni(FileInfo file, string section, string key)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(key);
        var inSection = false;
        foreach (var raw in File.ReadLines(file.FullName))
        {
            var line = raw.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
                inSection = line[1..^1].Equals(section, StringComparison.OrdinalIgnoreCase);
            else if (
                inSection
                && line.IndexOf('=') is var split
                && split > 0
                && line[..split].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)
            )
            {
                var value = line[(split + 1)..];
                return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            }
        }
        return null;
    }

    public static string? ReadHtmlTitle(FileInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);
        using var input = file.OpenRead();
        var head = new byte[Math.Min(input.Length, HtmlHeadBytes)];
        var length = input.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        var match = TitleTag().Match(Encoding.UTF8.GetString(head, 0, length));
        if (!match.Success)
            return null;
        var decoded = WebUtility.HtmlDecode(match.Groups["text"].Value);
        return string.IsNullOrWhiteSpace(decoded) ? null : decoded.Trim();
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
