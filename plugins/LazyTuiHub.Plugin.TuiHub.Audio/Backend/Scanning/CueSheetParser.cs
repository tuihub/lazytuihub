using System.Globalization;
using System.Text.RegularExpressions;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal static partial class CueSheetParser
{
    private const int FramesPerSecond = 75;
    private const int SecondsPerMinute = 60;
    private const int MillisecondsPerSecond = 1000;
    private const string IndexPrimary = "01";
    private const string IndexPreGap = "00";

    public static ParsedCueSheet ParseFile(string cueFilePath)
    {
        var text = AudioTextEncoding.ReadAutoDecodedText(cueFilePath);
        return Parse(text, Path.GetDirectoryName(cueFilePath) ?? string.Empty);
    }

    public static ParsedCueSheet Parse(string content, string baseDirectory)
    {
        var state = new CueParseState();
        foreach (var rawLine in content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            ProcessLine(rawLine.Trim(), state);

        var entries = BuildTrackEntries(state);
        return new ParsedCueSheet(baseDirectory, state.AlbumTitle, state.AlbumPerformer, entries);
    }

    private static void ProcessLine(string line, CueParseState state)
    {
        if (line.Length == 0 || line.StartsWith("REM ", StringComparison.OrdinalIgnoreCase))
            return;

        if (TryHandleFileDirective(line, state))
            return;
        if (TryHandleTrackDirective(line, state))
            return;
        if (TryHandleMetadataDirective(line, state))
            return;
        TryHandleIndexDirective(line, state);
    }

    private static bool TryHandleFileDirective(string line, CueParseState state)
    {
        var fileMatch = FileDirectivePattern().Match(line);
        if (!fileMatch.Success)
            return false;
        state.CurrentFile = fileMatch.Groups["name"].Value.Trim();
        state.ActiveTrack = null;
        return true;
    }

    private static bool TryHandleTrackDirective(string line, CueParseState state)
    {
        var trackMatch = TrackDirectivePattern().Match(line);
        if (!trackMatch.Success)
            return false;
        if (int.TryParse(trackMatch.Groups["num"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var num))
        {
            state.ActiveTrack = new RawCueTrack(num, state.CurrentFile);
            state.Tracks.Add(state.ActiveTrack);
        }
        return true;
    }

    private static bool TryHandleMetadataDirective(string line, CueParseState state)
    {
        if (TryReadQuotedOrTail(line, "TITLE", out var titleValue))
        {
            if (state.ActiveTrack is null)
                state.AlbumTitle = titleValue;
            else
                state.ActiveTrack.Title = titleValue;
            return true;
        }
        if (TryReadQuotedOrTail(line, "PERFORMER", out var performerValue))
        {
            if (state.ActiveTrack is null)
                state.AlbumPerformer = performerValue;
            else
                state.ActiveTrack.Performer = performerValue;
            return true;
        }
        return false;
    }

    private static void TryHandleIndexDirective(string line, CueParseState state)
    {
        if (state.ActiveTrack is null)
            return;
        var indexMatch = IndexDirectivePattern().Match(line);
        if (!indexMatch.Success)
            return;

        var idxNum = indexMatch.Groups["idx"].Value;
        var ms = ParseCueTimestampMs(
            indexMatch.Groups["min"].Value,
            indexMatch.Groups["sec"].Value,
            indexMatch.Groups["frm"].Value
        );
        if (string.Equals(idxNum, IndexPrimary, StringComparison.Ordinal))
            state.ActiveTrack.Index01Ms = ms;
        else if (string.Equals(idxNum, IndexPreGap, StringComparison.Ordinal) && !state.ActiveTrack.Index01Ms.HasValue)
            state.ActiveTrack.Index00Ms = ms;
    }

    private static List<CueTrackEntry> BuildTrackEntries(CueParseState state)
    {
        var entries = new List<CueTrackEntry>(state.Tracks.Count);
        foreach (var byFile in state.Tracks.GroupBy(t => t.FileName, StringComparer.OrdinalIgnoreCase))
        {
            var ordered = byFile.OrderBy(t => t.TrackNumber).ToArray();
            for (var i = 0; i < ordered.Length; i++)
            {
                var current = ordered[i];
                var startMs = current.Index01Ms ?? current.Index00Ms ?? 0L;
                long? endMs = i + 1 < ordered.Length ? ordered[i + 1].Index01Ms ?? ordered[i + 1].Index00Ms : null;
                entries.Add(
                    new CueTrackEntry(
                        TrackNumber: current.TrackNumber,
                        Title: string.IsNullOrWhiteSpace(current.Title)
                            ? string.Create(CultureInfo.InvariantCulture, $"Track {current.TrackNumber:D2}")
                            : current.Title,
                        Performer: string.IsNullOrWhiteSpace(current.Performer)
                            ? state.AlbumPerformer
                            : current.Performer,
                        ReferencedFileName: current.FileName,
                        StartOffsetMs: Math.Max(0L, startMs),
                        EndOffsetMs: endMs.HasValue && endMs.Value > startMs ? endMs.Value : null
                    )
                );
            }
        }
        return entries;
    }

    private static bool TryReadQuotedOrTail(string line, string keyword, out string value)
    {
        value = string.Empty;
        if (!line.StartsWith(keyword, StringComparison.OrdinalIgnoreCase))
            return false;
        if (line.Length <= keyword.Length || !char.IsWhiteSpace(line[keyword.Length]))
            return false;
        var rest = line[keyword.Length..].Trim();
        if (rest.Length >= 2 && rest[0] == '"' && rest[^1] == '"')
            rest = rest[1..^1];
        value = rest.Trim();
        return true;
    }

    private static long ParseCueTimestampMs(string minText, string secText, string frameText)
    {
        var minutes = long.Parse(minText, NumberStyles.None, CultureInfo.InvariantCulture);
        var seconds = long.Parse(secText, NumberStyles.None, CultureInfo.InvariantCulture);
        var frames = long.Parse(frameText, NumberStyles.None, CultureInfo.InvariantCulture);
        var totalSeconds = minutes * SecondsPerMinute + seconds;
        return totalSeconds * MillisecondsPerSecond + frames * MillisecondsPerSecond / FramesPerSecond;
    }

    [GeneratedRegex(
        @"\AFILE\s+(?:""(?<name>[^""]+)""|(?<name>\S+))\s+\S+",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex FileDirectivePattern();

    [GeneratedRegex(
        @"\ATRACK\s+(?<num>\d{1,3})\s+AUDIO\b",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex TrackDirectivePattern();

    [GeneratedRegex(
        @"\AINDEX\s+(?<idx>\d{2})\s+(?<min>\d{1,3}):(?<sec>\d{2}):(?<frm>\d{2})\b",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex IndexDirectivePattern();

    private sealed class CueParseState
    {
        public string AlbumTitle { get; set; } = string.Empty;
        public string AlbumPerformer { get; set; } = string.Empty;
        public string CurrentFile { get; set; } = string.Empty;
        public RawCueTrack? ActiveTrack { get; set; }
        public List<RawCueTrack> Tracks { get; } = [];
    }

    private sealed class RawCueTrack(int trackNumber, string fileName)
    {
        public int TrackNumber { get; } = trackNumber;
        public string FileName { get; } = fileName;
        public string Title { get; set; } = string.Empty;
        public string Performer { get; set; } = string.Empty;
        public long? Index00Ms { get; set; }
        public long? Index01Ms { get; set; }
    }

    internal sealed record ParsedCueSheet(
        string BaseDirectory,
        string AlbumTitle,
        string AlbumPerformer,
        IReadOnlyList<CueTrackEntry> Tracks
    );

    internal sealed record CueTrackEntry(
        int TrackNumber,
        string Title,
        string Performer,
        string ReferencedFileName,
        long StartOffsetMs,
        long? EndOffsetMs
    );
}
