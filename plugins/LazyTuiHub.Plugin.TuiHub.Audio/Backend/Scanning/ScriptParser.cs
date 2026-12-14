using System.Globalization;
using System.Text.RegularExpressions;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal static partial class ScriptParser
{
    private const int SecondsPerHour = 3600;
    private const int SecondsPerMinute = 60;
    private const int MillisecondsPerSecond = 1000;
    private const int CentisecondMultiplier = 10;
    private const int DecisecondMultiplier = 100;
    private const int HoursMinutesSecondsCount = 3;
    private const int SecondsPartIndex = 2;

    public static ParsedScript ParseFile(string filePath)
    {
        var ext = Path.GetExtension(filePath).TrimStart('.').ToLowerInvariant();
        var content = AudioTextEncoding.ReadAutoDecodedText(filePath);
        return Parse(ext, content);
    }

    public static ParsedScript Parse(string format, string content)
    {
        var normalized = format.TrimStart('.').ToLowerInvariant();
        return normalized switch
        {
            "lrc" => ParseLrc(content),
            "vtt" => ParseCueBlocks(content, "vtt"),
            "srt" => ParseCueBlocks(content, "srt"),
            _ => ParsePlainText(content, string.IsNullOrWhiteSpace(normalized) ? "txt" : normalized),
        };
    }

    private static ParsedScript ParseLrc(string content)
    {
        var cues = new List<ScriptCueLine>();
        foreach (var rawLine in content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var matches = LrcTimestampPattern().Matches(rawLine);
            if (matches.Count == 0)
                continue;

            var text = LrcTimestampPattern().Replace(rawLine, string.Empty).Trim();
            if (string.IsNullOrEmpty(text))
                continue;

            cues.AddRange(
                matches
                    .Cast<Match>()
                    .Select(match =>
                    {
                        var startMs = ParseLrcTimestampMs(
                            match.Groups["min"].Value,
                            match.Groups["sec"].Value,
                            match.Groups["frac"].Value
                        );
                        return new ScriptCueLine(startMs, null, text);
                    })
            );
        }

        cues.Sort((left, right) => left.StartOffsetMs.CompareTo(right.StartOffsetMs));
        for (var i = 0; i + 1 < cues.Count; i++)
            cues[i] = cues[i] with { EndOffsetMs = cues[i + 1].StartOffsetMs };

        return new ParsedScript("lrc", Timed: cues.Count > 0, cues);
    }

    private static ParsedScript ParseCueBlocks(string content, string format)
    {
        var cues = new List<ScriptCueLine>();
        var lines = content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var i = 0;
        while (i < lines.Length)
        {
            var line = lines[i].Trim();
            var match = SubtitleRangePattern().Match(line);
            if (!match.Success)
            {
                i++;
                continue;
            }

            var startMs = ParseSubtitleTimestampMs(match.Groups["start"].Value);
            var endMs = ParseSubtitleTimestampMs(match.Groups["end"].Value);
            i++;
            var textLines = new List<string>();
            while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]))
            {
                textLines.Add(lines[i].Trim());
                i++;
            }
            var joined = string.Join("\n", textLines);
            if (!string.IsNullOrWhiteSpace(joined))
                cues.Add(new ScriptCueLine(startMs, endMs > startMs ? endMs : null, joined));
        }

        return new ParsedScript(format, Timed: cues.Count > 0, cues);
    }

    private static ParsedScript ParsePlainText(string content, string format)
    {
        var lines = content
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n')
            .Select(line => line.TrimEnd())
            .Where(line => line.Length > 0)
            .Select(line => new ScriptCueLine(0, null, line))
            .ToArray();
        return new ParsedScript(format, Timed: false, lines);
    }

    private static long ParseLrcTimestampMs(string minText, string secText, string fracText)
    {
        var minutes = long.Parse(minText, NumberStyles.None, CultureInfo.InvariantCulture);
        var seconds = long.Parse(secText, NumberStyles.None, CultureInfo.InvariantCulture);
        var frac = string.IsNullOrEmpty(fracText)
            ? 0L
            : fracText.Length switch
            {
                1 => long.Parse(fracText, NumberStyles.None, CultureInfo.InvariantCulture) * DecisecondMultiplier,
                2 => long.Parse(fracText, NumberStyles.None, CultureInfo.InvariantCulture) * CentisecondMultiplier,
                _ => long.Parse(fracText[..3], NumberStyles.None, CultureInfo.InvariantCulture),
            };
        return (minutes * SecondsPerMinute + seconds) * MillisecondsPerSecond + frac;
    }

    private static long ParseSubtitleTimestampMs(string raw)
    {
        var normalized = raw.Replace(',', '.');
        var parts = normalized.Split(':');
        long hours = 0;
        long minutes;
        string secPart;
        if (parts.Length == HoursMinutesSecondsCount)
        {
            hours = long.Parse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture);
            minutes = long.Parse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture);
            secPart = parts[SecondsPartIndex];
        }
        else
        {
            minutes = long.Parse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture);
            secPart = parts[1];
        }

        var secPieces = secPart.Split('.');
        var seconds = long.Parse(secPieces[0], NumberStyles.None, CultureInfo.InvariantCulture);
        var ms =
            secPieces.Length > 1
                ? long.Parse(secPieces[1].PadRight(3, '0')[..3], NumberStyles.None, CultureInfo.InvariantCulture)
                : 0L;
        return (hours * SecondsPerHour + minutes * SecondsPerMinute + seconds) * MillisecondsPerSecond + ms;
    }

    [GeneratedRegex(
        @"\[(?<min>\d{1,3}):(?<sec>\d{2})(?:[.:](?<frac>\d{1,3}))?\]",
        RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex LrcTimestampPattern();

    [GeneratedRegex(
        @"(?<start>(?:\d{1,2}:)?\d{2}:\d{2}[.,]\d{1,3})\s*-->\s*(?<end>(?:\d{1,2}:)?\d{2}:\d{2}[.,]\d{1,3})",
        RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex SubtitleRangePattern();

    internal sealed record ParsedScript(string Format, bool Timed, IReadOnlyList<ScriptCueLine> Cues);
}
