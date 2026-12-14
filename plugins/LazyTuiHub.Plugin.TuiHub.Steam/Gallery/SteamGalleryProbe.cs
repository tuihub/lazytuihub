using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using LazyTuiHub.Plugin.TuiHub.Gallery;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal sealed partial class SteamGalleryProbe(IServiceProvider services, IPluginAvailability? availability = null)
    : IGallerySourceProbe
{
    private const string ProviderId = "steam";
    private const string ScreenshotCategory = "Screenshot";
    private const int ProbeOrder = 20;
    private const int AppIdDepth = 2;
    private const int EntryDepth = 3;
    private const int AppIdSegmentOffset = 2;
    private const int ScreenshotsSegmentOffset = 3;
    private const int MinimumRemoteSegments = 4;

    private readonly ConcurrentDictionary<string, CachedVdf> vdfCache = new(StringComparer.OrdinalIgnoreCase);

    public int Order => ProbeOrder;

    public GalleryObservationHint? Inspect(string scanRoot, FileInfo file)
    {
        var segments = file.FullName.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries
        );
        if (!TryExtractSteamAppId(segments, out var appId))
            return null;

        var vdfEntry = TryLookupVdfEntry(file, appId);
        var capturedAt = vdfEntry?.CreatedAt ?? TryParseSteamFilenameTimestamp(file.Name);
        var caption = vdfEntry?.Caption ?? string.Empty;
        var linked = SteamGamesBinding.TryResolveLinkedGame(services, availability, appId);

        return new GalleryObservationHint(
            Provider: ProviderId,
            ExternalId: appId,
            Category: ScreenshotCategory,
            GameId: linked?.GameId,
            GameTitle: linked?.GameTitle,
            Caption: string.IsNullOrWhiteSpace(caption) ? null : caption,
            CapturedAt: capturedAt
        );
    }

    private static bool TryExtractSteamAppId(string[] segments, out string appId)
    {
        appId = string.Empty;
        for (var i = 0; i + MinimumRemoteSegments <= segments.Length; i++)
        {
            if (
                string.Equals(segments[i], "760", StringComparison.OrdinalIgnoreCase)
                && string.Equals(segments[i + 1], "remote", StringComparison.OrdinalIgnoreCase)
                && AllAsciiDigits(segments[i + AppIdSegmentOffset])
                && string.Equals(
                    segments[i + ScreenshotsSegmentOffset],
                    "screenshots",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                appId = segments[i + AppIdSegmentOffset];
                return true;
            }
        }
        return false;
    }

    private VdfScreenshotEntry? TryLookupVdfEntry(FileInfo file, string appId)
    {
        var dir = file.Directory;
        while (dir is not null)
        {
            if (string.Equals(dir.Name, "760", StringComparison.OrdinalIgnoreCase))
            {
                var vdfPath = Path.Combine(dir.FullName, "screenshots.vdf");
                if (!File.Exists(vdfPath))
                    return null;
                var parsed = GetOrParseVdf(vdfPath);
                return parsed.TryGetValue((appId, file.Name), out var entry) ? entry : null;
            }
            dir = dir.Parent;
        }
        return null;
    }

    private Dictionary<(string AppId, string FileName), VdfScreenshotEntry> GetOrParseVdf(string vdfPath)
    {
        var ticks = File.GetLastWriteTimeUtc(vdfPath).Ticks;
        if (vdfCache.TryGetValue(vdfPath, out var cached) && cached.LastWriteTicks == ticks)
            return cached.Entries;

        var parsed = ParseScreenshotsVdf(vdfPath);
        vdfCache[vdfPath] = new CachedVdf(ticks, parsed);
        return parsed;
    }

    private static Dictionary<(string AppId, string FileName), VdfScreenshotEntry> ParseScreenshotsVdf(string vdfPath)
    {
        var entries = new Dictionary<(string, string), VdfScreenshotEntry>(TupleComparer.Instance);
        string content;
        try
        {
            content = File.ReadAllText(vdfPath, Encoding.UTF8);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return entries;
        }

        var state = new VdfParseState();
        foreach (var token in TokenizeVdf(content))
            ProcessVdfToken(token, state, entries);

        return entries;
    }

    private static void ProcessVdfToken(
        string token,
        VdfParseState state,
        Dictionary<(string, string), VdfScreenshotEntry> entries
    )
    {
        if (string.Equals(token, "{", StringComparison.Ordinal))
        {
            state.EnterBlock();
            return;
        }
        if (string.Equals(token, "}", StringComparison.Ordinal))
        {
            state.ExitBlock(entries);
            return;
        }
        state.AcceptValue(token);
    }

    private static IEnumerable<string> TokenizeVdf(string content)
    {
        var index = 0;
        while (index < content.Length)
        {
            index = SkipWhitespaceAndComments(content, index);
            if (index >= content.Length)
                yield break;

            var ch = content[index];
            if (ch is '{' or '}')
            {
                yield return ch.ToString();
                index++;
            }
            else if (ch == '"')
            {
                yield return ReadQuotedToken(content, ref index);
            }
            else
            {
                yield return ReadBareToken(content, ref index);
            }
        }
    }

    private static int SkipWhitespaceAndComments(string content, int index)
    {
        while (index < content.Length)
        {
            if (char.IsWhiteSpace(content[index]))
            {
                index++;
            }
            else if (index + 1 < content.Length && content[index] == '/' && content[index + 1] == '/')
            {
                var nl = content.IndexOf('\n', index);
                return nl < 0 ? content.Length : nl + 1;
            }
            else
            {
                break;
            }
        }
        return index;
    }

    private static string ReadQuotedToken(string content, ref int index)
    {
        index++;
        var sb = new StringBuilder();
        while (index < content.Length && content[index] != '"')
        {
            if (content[index] == '\\' && index + 1 < content.Length)
            {
                index++;
                sb.Append(
                    content[index] switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        _ => content[index],
                    }
                );
            }
            else
            {
                sb.Append(content[index]);
            }
            index++;
        }
        if (index < content.Length)
            index++;
        return sb.ToString();
    }

    private static string ReadBareToken(string content, ref int index)
    {
        var start = index;
        while (index < content.Length && !char.IsWhiteSpace(content[index]) && content[index] is not ('{' or '}'))
            index++;
        return content[start..index];
    }

    private static DateTimeOffset? TryParseSteamFilenameTimestamp(string fileName)
    {
        var match = SteamTimestampPattern().Match(fileName);
        if (!match.Success)
            return null;
        return DateTimeOffset.TryParseExact(
            match.Groups["ts"].Value,
            "yyyyMMddHHmmss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed
        )
            ? parsed
            : null;
    }

    private static bool AllAsciiDigits(string value) => value.Length > 0 && value.All(char.IsAsciiDigit);

    [GeneratedRegex(@"\A(?<ts>\d{14})_\d+", RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking)]
    private static partial Regex SteamTimestampPattern();

    private sealed class VdfParseState
    {
        private readonly Stack<string> keyStack = new();
        private string? pendingKey;
        private string? currentAppId;
        private string? currentFilename;
        private string? currentCaption;
        private DateTimeOffset? currentCreatedAt;

        public void EnterBlock()
        {
            keyStack.Push(pendingKey ?? string.Empty);
            if (keyStack.Count == AppIdDepth && AllAsciiDigits(keyStack.Peek()))
                currentAppId = keyStack.Peek();
            else if (keyStack.Count == EntryDepth)
                ResetEntry();
            pendingKey = null;
        }

        public void ExitBlock(Dictionary<(string, string), VdfScreenshotEntry> entries)
        {
            if (keyStack.Count == EntryDepth && currentAppId is not null && !string.IsNullOrWhiteSpace(currentFilename))
            {
                var fileName = Path.GetFileName(currentFilename.Replace('\\', '/'));
                entries[(currentAppId, fileName)] = new VdfScreenshotEntry(
                    currentCaption ?? string.Empty,
                    currentCreatedAt
                );
            }
            if (keyStack.Count == AppIdDepth)
                currentAppId = null;
            if (keyStack.Count > 0)
                keyStack.Pop();
            pendingKey = null;
        }

        public void AcceptValue(string token)
        {
            if (pendingKey is null)
            {
                pendingKey = token;
                return;
            }
            if (keyStack.Count == EntryDepth)
                ApplyEntryProperty(pendingKey, token);
            pendingKey = null;
        }

        private void ResetEntry()
        {
            currentFilename = null;
            currentCaption = null;
            currentCreatedAt = null;
        }

        private void ApplyEntryProperty(string key, string value)
        {
            if (string.Equals(key, "filename", StringComparison.OrdinalIgnoreCase))
                currentFilename = value;
            else if (string.Equals(key, "caption", StringComparison.OrdinalIgnoreCase))
                currentCaption = value;
            else if (
                string.Equals(key, "creation", StringComparison.OrdinalIgnoreCase)
                && long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unixSeconds)
                && unixSeconds > 0
            )
                currentCreatedAt = DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
        }
    }

    private sealed record VdfScreenshotEntry(string Caption, DateTimeOffset? CreatedAt);

    private sealed record CachedVdf(
        long LastWriteTicks,
        Dictionary<(string AppId, string FileName), VdfScreenshotEntry> Entries
    );

    private sealed class TupleComparer : IEqualityComparer<(string AppId, string FileName)>
    {
        public static TupleComparer Instance { get; } = new();

        public bool Equals((string AppId, string FileName) x, (string AppId, string FileName) y) =>
            string.Equals(x.AppId, y.AppId, StringComparison.Ordinal)
            && string.Equals(x.FileName, y.FileName, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string AppId, string FileName) obj) =>
            HashCode.Combine(
                StringComparer.Ordinal.GetHashCode(obj.AppId),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.FileName)
            );
    }
}
