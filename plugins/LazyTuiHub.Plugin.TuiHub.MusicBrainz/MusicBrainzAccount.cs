using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Audio;

namespace LazyTuiHub.Plugin.TuiHub.MusicBrainz;

internal sealed class MusicBrainzAccount(MusicBrainzClient mbClient) : AudioAccountProvider
{
    private const int CollectionPageLimit = 50;

    public override string Id => "musicbrainz";
    public override string DisplayName => "MusicBrainz Collections";
    public override Uri SignInPage { get; } = new("https://musicbrainz.org/account/applications");
    public override string CredentialLabel => "OAuth Bearer token";

    public override async Task<PlatformAudioIdentity> IdentifyAsync(
        HttpClient client,
        string secret,
        CancellationToken token
    )
    {
        if (string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("MusicBrainz OAuth Bearer token is required.", nameof(secret));

        var payload = await mbClient.QueryWs2Async("collection?fmt=json", secret, token);
        var editor = ExtractEditorName(payload) ?? "musicbrainz";
        return new PlatformAudioIdentity(editor, editor);
    }

    public override async Task<IReadOnlyList<PlatformAudioWork>> LibraryAsync(
        HttpClient client,
        string externalAccountId,
        string secret,
        CancellationToken token
    )
    {
        if (string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("MusicBrainz OAuth Bearer token is required.", nameof(secret));

        var root = await mbClient.QueryWs2Async("collection?fmt=json", secret, token);
        var releaseCollections = ExtractReleaseCollections(root);
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var works = new List<PlatformAudioWork>();

        foreach (var (collectionId, collectionName) in releaseCollections)
        {
            var path = string.Create(
                CultureInfo.InvariantCulture,
                $"collection/{Uri.EscapeDataString(collectionId)}/releases?fmt=json&limit={CollectionPageLimit}"
            );
            var page = await mbClient.QueryWs2Async(path, secret, token);
            AppendCollectionReleases(page, collectionName, seenIds, works);
        }

        return works;
    }

    private static List<(string Id, string Name)> ExtractReleaseCollections(JsonElement root)
    {
        var result = new List<(string Id, string Name)>();
        if (!root.TryGetProperty("collections", out var collections) || collections.ValueKind != JsonValueKind.Array)
            return result;

        foreach (var collection in collections.EnumerateArray())
        {
            if (collection.ValueKind != JsonValueKind.Object)
                continue;
            var entityType = collection.TryGetProperty("entity-type", out var typeProp) ? typeProp.GetString() : null;
            if (!string.Equals(entityType, "release", StringComparison.OrdinalIgnoreCase))
                continue;
            var id = collection.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(id))
                continue;
            var name = collection.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
            result.Add((id, string.IsNullOrWhiteSpace(name) ? "Collected" : name));
        }
        return result;
    }

    private static void AppendCollectionReleases(
        JsonElement page,
        string collectionName,
        HashSet<string> seenIds,
        List<PlatformAudioWork> target
    )
    {
        if (!page.TryGetProperty("releases", out var releases) || releases.ValueKind != JsonValueKind.Array)
            return;

        foreach (var release in releases.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object || !release.TryGetProperty("id", out _))
                continue;
            var meta = MusicBrainzCatalog.ParseRelease(release);
            if (!seenIds.Add(meta.ExternalId))
                continue;
            target.Add(
                new PlatformAudioWork(
                    ExternalId: meta.ExternalId,
                    Title: meta.Title,
                    Status: collectionName,
                    Category: meta.Category,
                    ReleaseCode: meta.ReleaseCode,
                    Circle: meta.Circle,
                    Composer: meta.Composer,
                    ReleaseDate: meta.ReleaseDate,
                    SourceUri: meta.SourceUri,
                    Tags: meta.Tags
                )
            );
        }
    }

    private static string? ExtractEditorName(JsonElement payload)
    {
        if (!payload.TryGetProperty("collections", out var list) || list.ValueKind != JsonValueKind.Array)
            return null;
        foreach (var col in list.EnumerateArray())
        {
            if (col.TryGetProperty("editor", out var editor) && editor.ValueKind == JsonValueKind.String)
            {
                var name = editor.GetString()?.Trim();
                if (!string.IsNullOrEmpty(name))
                    return name;
            }
        }
        return null;
    }
}
