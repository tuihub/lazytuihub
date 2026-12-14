using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Audio;

namespace LazyTuiHub.Plugin.TuiHub.MusicBrainz;

internal sealed class MusicBrainzCatalog(MusicBrainzClient client) : IAudioCatalog
{
    private const string ProviderKey = "musicbrainz";
    private const int DefaultSearchLimit = 20;
    private const int CodeSearchLimit = 10;

    public string ProviderId => ProviderKey;
    public string DisplayName => "MusicBrainz";
    public bool IsAvailable => true;
    public bool SupportsCodeLookup => true;
    public string StatusDetail => "Official MusicBrainz /ws/2/ API (supports MBID and catalog numbers)";

    public async Task<AudioCatalogMetadata[]> SearchAsync(string query, CancellationToken token)
    {
        var trimmed = query.Trim();
        if (trimmed.StartsWith("mbid:", StringComparison.OrdinalIgnoreCase))
        {
            var id = trimmed[5..].Trim();
            try
            {
                return [await LookupAsync(id, token)];
            }
            catch (KeyNotFoundException)
            {
                return [];
            }
        }

        if (Guid.TryParse(trimmed, out _))
        {
            try
            {
                return [await LookupAsync(trimmed, token)];
            }
            catch (KeyNotFoundException)
            {
                return [];
            }
        }

        var luceneQuery = trimmed.StartsWith("catno:", StringComparison.OrdinalIgnoreCase)
            ? $"catno:\"{trimmed[6..].Trim().Replace("\"", string.Empty, StringComparison.Ordinal)}\""
            : trimmed;
        var limit = trimmed.StartsWith("catno:", StringComparison.OrdinalIgnoreCase)
            ? CodeSearchLimit
            : DefaultSearchLimit;

        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"release?query={Uri.EscapeDataString(luceneQuery)}&fmt=json&limit={limit}"
        );
        var root = await client.QueryWs2Async(path, bearerToken: null, token);
        if (!root.TryGetProperty("releases", out var releases) || releases.ValueKind != JsonValueKind.Array)
            return [];

        return releases
            .EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.Object && item.TryGetProperty("id", out _))
            .Select(item => ParseRelease(item))
            .ToArray();
    }

    public async Task<AudioCatalogMetadata> LookupAsync(string externalId, CancellationToken token)
    {
        var trimmed = externalId.Trim();
        if (!Guid.TryParse(trimmed, out _))
            throw new ArgumentException("MusicBrainz release ID must be a valid UUID (MBID).", nameof(externalId));

        var release = await client.QueryWs2Async(
            $"release/{Uri.EscapeDataString(trimmed)}?inc=artist-credits+labels+genres&fmt=json",
            bearerToken: null,
            token
        );
        return ParseRelease(release);
    }

    internal static AudioCatalogMetadata ParseRelease(JsonElement release)
    {
        var id = release.GetProperty("id").GetString()!;
        var title = ReadString(release, "title") ?? $"MusicBrainz {id}";
        var date = ReadString(release, "date");
        var disambiguation = ReadString(release, "disambiguation");
        var artist = ReadArtistCredit(release);
        var (labelName, catalogNumber) = ReadLabelInfo(release);
        var genres = ReadGenres(release);
        var category = InferReleaseCategory(release);

        return new AudioCatalogMetadata(
            ProviderId: ProviderKey,
            ExternalId: id,
            Title: title,
            SourceUri: MusicBrainzClient.ReleasePageUri(id),
            Summary: string.IsNullOrWhiteSpace(disambiguation) ? null : disambiguation,
            ReleaseDate: string.IsNullOrWhiteSpace(date) ? null : date,
            Category: category,
            ReleaseCode: catalogNumber,
            Circle: labelName,
            Composer: artist,
            Tags: genres
        );
    }

    private static string? InferReleaseCategory(JsonElement release)
    {
        if (
            release.TryGetProperty("release-group", out var rg)
            && rg.ValueKind == JsonValueKind.Object
            && rg.TryGetProperty("secondary-types", out var secondary)
            && secondary.ValueKind == JsonValueKind.Array
        )
        {
            foreach (var item in secondary.EnumerateArray())
            {
                var value = item.GetString();
                if (string.Equals(value, "Soundtrack", StringComparison.OrdinalIgnoreCase))
                    return "Soundtrack";
                if (string.Equals(value, "Audio drama", StringComparison.OrdinalIgnoreCase))
                    return "Drama";
            }
        }
        return null;
    }

    private static string? ReadArtistCredit(JsonElement release)
    {
        if (!release.TryGetProperty("artist-credit", out var credits) || credits.ValueKind != JsonValueKind.Array)
            return null;
        var parts = new List<string>();
        foreach (var entry in credits.EnumerateArray())
        {
            var name = ReadString(entry, "name");
            if (string.IsNullOrWhiteSpace(name) && entry.TryGetProperty("artist", out var artistObj))
                name = ReadString(artistObj, "name");
            if (!string.IsNullOrWhiteSpace(name))
            {
                parts.Add(name.Trim());
                var joinPhrase = ReadString(entry, "joinphrase");
                if (!string.IsNullOrEmpty(joinPhrase))
                    parts.Add(joinPhrase);
            }
        }
        var combined = string.Concat(parts).Trim();
        return combined.Length > 0 ? combined : null;
    }

    private static (string? Label, string? CatalogNumber) ReadLabelInfo(JsonElement release)
    {
        if (!release.TryGetProperty("label-info", out var labels) || labels.ValueKind != JsonValueKind.Array)
            return (null, null);

        string? labelName = null;
        string? catalogNo = null;
        foreach (var entry in labels.EnumerateArray())
        {
            if (catalogNo is null)
                catalogNo = ReadString(entry, "catalog-number");
            if (
                labelName is null
                && entry.TryGetProperty("label", out var labelObj)
                && labelObj.ValueKind == JsonValueKind.Object
            )
                labelName = ReadString(labelObj, "name");
            if (labelName is not null && catalogNo is not null)
                break;
        }
        return (labelName, catalogNo);
    }

    private static string[]? ReadGenres(JsonElement release)
    {
        if (!release.TryGetProperty("genres", out var genres) || genres.ValueKind != JsonValueKind.Array)
            return null;
        var list = genres
            .EnumerateArray()
            .Select(g => ReadString(g, "name"))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return list.Length > 0 ? list : null;
    }

    private static string? ReadString(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String ? prop.GetString() : null;
}
