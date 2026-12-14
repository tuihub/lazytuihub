using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Gallery;

namespace LazyTuiHub.Plugin.TuiHub.Danbooru;

internal sealed class DanbooruCatalog(DanbooruClient client) : IGalleryCatalog
{
    private const string ProviderKey = "danbooru";
    private const int DefaultSearchLimit = 20;
    private const int HashSearchLimit = 5;
    private const int MaxTagsImported = 24;

    public string ProviderId => ProviderKey;
    public string DisplayName => "Danbooru";
    public bool IsAvailable => true;
    public bool SupportsHashLookup => true;
    public string StatusDetail => "Official Danbooru REST API (supports MD5 and tag search)";

    public async Task<GalleryCatalogMetadata[]> SearchAsync(string query, CancellationToken token)
    {
        var trimmed = query.Trim();
        if (trimmed.All(char.IsAsciiDigit))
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

        var limit = trimmed.StartsWith("md5:", StringComparison.OrdinalIgnoreCase)
            ? HashSearchLimit
            : DefaultSearchLimit;
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"posts.json?tags={Uri.EscapeDataString(trimmed)}&limit={limit}"
        );
        var root = await client.GetJsonAsync(path, basicCredentials: null, token);
        if (root.ValueKind != JsonValueKind.Array)
            return [];

        return root.EnumerateArray()
            .Where(post => post.ValueKind == JsonValueKind.Object && post.TryGetProperty("id", out _))
            .Select(post => ParsePost(post, client.EndpointBase))
            .ToArray();
    }

    public async Task<GalleryCatalogMetadata> LookupAsync(string externalId, CancellationToken token)
    {
        var trimmed = externalId.Trim();
        if (string.IsNullOrEmpty(trimmed) || !trimmed.All(char.IsAsciiDigit))
            throw new ArgumentException("Danbooru post ID must be numeric.", nameof(externalId));

        var post = await client.GetJsonAsync($"posts/{trimmed}.json", basicCredentials: null, token);
        return ParsePost(post, client.EndpointBase);
    }

    internal static GalleryCatalogMetadata ParsePost(JsonElement post, string endpointBase)
    {
        var id = post.GetProperty("id").GetInt64().ToString(CultureInfo.InvariantCulture);
        var artists = SplitTags(ReadString(post, "tag_string_artist"));
        var characters = SplitTags(ReadString(post, "tag_string_character"));
        var copyrights = SplitTags(ReadString(post, "tag_string_copyright"));
        var generals = SplitTags(ReadString(post, "tag_string_general"));
        var creator = artists.Length > 0 ? FormatTag(artists[0]) : null;
        var title = ComposeTitle(id, characters, copyrights, artists);
        var tags = characters
            .Concat(copyrights)
            .Concat(generals)
            .Select(FormatTag)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxTagsImported)
            .ToArray();
        var md5 = ReadString(post, "md5");
        var createdAt = TryParseTime(ReadString(post, "created_at"));
        var originalSource = ReadString(post, "source");
        var sourceUri = $"{endpointBase}/posts/{id}";

        return new GalleryCatalogMetadata(
            ProviderId: ProviderKey,
            ExternalId: id,
            Title: title,
            SourceUri: sourceUri,
            Creator: creator,
            Category: "Artwork",
            Tags: tags,
            Summary: string.IsNullOrWhiteSpace(originalSource) ? null : $"Source: {originalSource}",
            CapturedAt: createdAt,
            ContentMd5: string.IsNullOrWhiteSpace(md5) ? null : md5.ToLowerInvariant()
        );
    }

    private static string ComposeTitle(string id, string[] characters, string[] copyrights, string[] artists)
    {
        if (characters.Length > 0 && copyrights.Length > 0)
            return $"{FormatTag(characters[0])} ({FormatTag(copyrights[0])})";
        if (characters.Length > 0)
            return FormatTag(characters[0]);
        if (copyrights.Length > 0)
            return $"{FormatTag(copyrights[0])} #{id}";
        if (artists.Length > 0)
            return $"{FormatTag(artists[0])} #{id}";
        return $"Danbooru #{id}";
    }

    private static string[] SplitTags(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? [] : raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static string FormatTag(string tag) => tag.Replace('_', ' ').Trim();

    private static string? ReadString(JsonElement obj, string property) =>
        obj.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static DateTimeOffset? TryParseTime(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed
        )
            ? parsed
            : null;
}
