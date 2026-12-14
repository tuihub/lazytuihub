using LazyTuiHub.Plugin.TuiHub.Audio;

namespace LazyTuiHub.Plugin.TuiHub.MusicBrainz;

internal sealed class MusicBrainzTagProbe : IAudioWorkProbe
{
    private static readonly string[] AlbumMbidKeys =
    [
        "MUSICBRAINZ_ALBUMID",
        "MusicBrainz Album Id",
        "TXXX:MusicBrainz Album Id",
    ];

    private static readonly string[] CatalogNumberKeys = ["CATALOGNUMBER", "Catalog Number", "TXXX:CATALOGNUMBER"];

    private const int ProbeOrder = 35;

    public int Order => ProbeOrder;

    public AudioWorkHint? Inspect(
        string scanRoot,
        string workRoot,
        IReadOnlyList<FileInfo> audioFiles,
        IReadOnlyList<InspectedAudioFile> samples
    )
    {
        string? mbid = null;
        string? catalogNumber = null;

        foreach (var fields in samples.Select(sample => sample.AdditionalFields).Where(f => f is { Count: > 0 }))
        {
            mbid ??= FindFirstMatchingUuid(fields!, AlbumMbidKeys);
            catalogNumber ??= FindFirstField(fields!, CatalogNumberKeys);
            if (mbid is not null && catalogNumber is not null)
                break;
        }

        if (mbid is null && catalogNumber is null)
            return null;

        return new AudioWorkHint(
            Provider: mbid is not null ? "musicbrainz" : null,
            ExternalId: mbid,
            ReleaseCode: catalogNumber
        );
    }

    private static string? FindFirstMatchingUuid(IReadOnlyDictionary<string, string> fields, string[] keys)
    {
        var candidate = FindFirstField(fields, keys);
        return candidate is not null && Guid.TryParse(candidate, out var parsed) ? parsed.ToString("D") : null;
    }

    private static string? FindFirstField(IReadOnlyDictionary<string, string> fields, string[] keys)
    {
        foreach (var key in keys)
        {
            if (fields.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }
        return null;
    }
}
