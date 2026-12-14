using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ATL;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed partial class AudioFileInspector(string pluginDataDirectory) : IAudioFileInspector
{
    private const string CoversFolder = "covers";
    private const int MinimumEmbeddedPictureBytes = 64;

    private static readonly HashSet<string> LosslessFormats = new(StringComparer.OrdinalIgnoreCase)
    {
        "wav",
        "flac",
        "alac",
        "aiff",
        "aif",
        "ape",
        "wv",
    };

    private readonly string coversDirectory = Path.Combine(pluginDataDirectory, CoversFolder);

    public InspectedAudioFile Inspect(FileInfo file, int fallbackDisc, int fallbackTrack)
    {
        ArgumentNullException.ThrowIfNull(file);
        var ext = file.Extension.TrimStart('.').ToLowerInvariant();
        var (parsedDisc, parsedTrack, parsedTitle) = ParseFilename(Path.GetFileNameWithoutExtension(file.Name));

        try
        {
            var track = new Track(file.FullName);
            var durationMs = Math.Max(0L, (long)Math.Round(track.DurationMs));
            var disc = track.DiscNumber > 0 ? track.DiscNumber.Value : parsedDisc ?? fallbackDisc;
            var number = track.TrackNumber > 0 ? track.TrackNumber.Value : parsedTrack ?? fallbackTrack;
            var title = !string.IsNullOrWhiteSpace(track.Title) ? track.Title.Trim() : parsedTitle;
            var artist = FirstNonBlank(track.Artist, track.AlbumArtist);
            var album = track.Album?.Trim() ?? string.Empty;
            var year = track.Year is > 0 ? track.Year.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;
            var lossless = LosslessFormats.Contains(ext);
            var embeddedCover = ExtractFirstCover(file.FullName, track.EmbeddedPictures);
            var extraFields = CopyAdditionalFields(track.AdditionalFields, track.CatalogNumber);

            return new InspectedAudioFile(
                Title: title,
                Artist: artist,
                Album: album,
                DiscNumber: Math.Max(1, disc),
                TrackNumber: Math.Max(1, number),
                Format: ext,
                BitrateKbps: Math.Max(0, track.Bitrate),
                SampleRateHz: Math.Max(0, (int)Math.Round(track.SampleRate)),
                Lossless: lossless,
                DurationMs: durationMs,
                ReleaseYear: year,
                EmbeddedCoverPath: embeddedCover,
                AdditionalFields: extraFields
            );
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new InspectedAudioFile(
                Title: parsedTitle,
                Artist: string.Empty,
                Album: string.Empty,
                DiscNumber: Math.Max(1, parsedDisc ?? fallbackDisc),
                TrackNumber: Math.Max(1, parsedTrack ?? fallbackTrack),
                Format: ext,
                BitrateKbps: 0,
                SampleRateHz: 0,
                Lossless: LosslessFormats.Contains(ext),
                DurationMs: 0,
                ReleaseYear: string.Empty,
                EmbeddedCoverPath: null
            );
        }
    }

    private static Dictionary<string, string>? CopyAdditionalFields(
        IDictionary<string, string>? fields,
        string? catalogNumber
    )
    {
        var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (fields is { Count: > 0 })
        {
            foreach (var (key, value) in fields)
            {
                if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(value))
                    copy[key.Trim()] = value.Trim();
            }
        }
        if (!string.IsNullOrWhiteSpace(catalogNumber))
            copy.TryAdd("CATALOGNUMBER", catalogNumber.Trim());
        return copy.Count > 0 ? copy : null;
    }

    private string? ExtractFirstCover(string sourceFilePath, IList<PictureInfo>? pictures)
    {
        if (pictures is null || pictures.Count == 0)
            return null;
        var picture = pictures.FirstOrDefault(p => p.PictureData is { Length: >= MinimumEmbeddedPictureBytes });
        if (picture?.PictureData is null)
            return null;

        Directory.CreateDirectory(coversDirectory);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sourceFilePath)));
        var ext = picture.MimeType?.Contains("png", StringComparison.OrdinalIgnoreCase) == true ? ".png" : ".jpg";
        var target = Path.Combine(coversDirectory, hash + ext);
        if (!File.Exists(target))
            File.WriteAllBytes(target, picture.PictureData);
        return target;
    }

    internal static (int? Disc, int? Track, string Title) ParseFilename(string fileNameWithoutExtension)
    {
        var match = TrackFilenamePattern().Match(fileNameWithoutExtension.Trim());
        if (!match.Success)
            return (null, null, CleanSegment(fileNameWithoutExtension));

        int? disc =
            match.Groups["disc"].Success
            && int.TryParse(match.Groups["disc"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var d)
                ? d
                : null;
        int? track = int.TryParse(
            match.Groups["track"].Value,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var t
        )
            ? t
            : null;
        var title = CleanSegment(match.Groups["title"].Value);
        return (disc, track, string.IsNullOrWhiteSpace(title) ? fileNameWithoutExtension : title);
    }

    private static string FirstNonBlank(string? primary, string? fallback)
    {
        if (!string.IsNullOrWhiteSpace(primary))
            return primary.Trim();
        if (!string.IsNullOrWhiteSpace(fallback))
            return fallback.Trim();
        return string.Empty;
    }

    private static string CleanSegment(string value)
    {
        var cleaned = value.Replace('_', ' ').Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? value.Trim() : cleaned;
    }

    [GeneratedRegex(
        @"\A(?:(?<disc>\d{1,2})[-.])?(?<track>\d{1,3})[\s._\-]+(?<title>.+)\z",
        RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex TrackFilenamePattern();
}
