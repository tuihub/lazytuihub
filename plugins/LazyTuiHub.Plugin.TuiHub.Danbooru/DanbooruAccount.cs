using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Gallery;

namespace LazyTuiHub.Plugin.TuiHub.Danbooru;

internal sealed class DanbooruAccount(DanbooruClient danbooru) : GalleryAccountProvider
{
    private const int FavoritesPageSize = 50;

    public override string Id => "danbooru";
    public override string DisplayName => "Danbooru Favorites";
    public override Uri SignInPage { get; } = new("https://danbooru.donmai.us/profile");
    public override string CredentialLabel => "username:api_key";

    public override async Task<PlatformGalleryIdentity> IdentifyAsync(
        HttpClient client,
        string secret,
        CancellationToken token
    )
    {
        ValidateCredentials(secret);
        var profile = await danbooru.GetJsonAsync("profile.json", secret.Trim(), token);
        var id = profile.GetProperty("id").GetInt64().ToString(CultureInfo.InvariantCulture);
        var name = profile.GetProperty("name").GetString() ?? id;
        return new PlatformGalleryIdentity(id, name);
    }

    public override async Task<IReadOnlyList<PlatformGalleryItem>> LibraryAsync(
        HttpClient client,
        string externalAccountId,
        string secret,
        CancellationToken token
    )
    {
        ValidateCredentials(secret);
        var profile = await danbooru.GetJsonAsync("profile.json", secret.Trim(), token);
        var actualId = profile.GetProperty("id").GetInt64().ToString(CultureInfo.InvariantCulture);
        if (!string.Equals(actualId, externalAccountId, StringComparison.Ordinal))
            throw new InvalidOperationException("Reconnect the Danbooru account.");

        var username = profile.GetProperty("name").GetString()!;
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"posts.json?tags={Uri.EscapeDataString("ordfav:" + username)}&limit={FavoritesPageSize}"
        );
        var posts = await danbooru.GetJsonAsync(path, secret.Trim(), token);
        if (posts.ValueKind != JsonValueKind.Array)
            return [];

        var results = new List<PlatformGalleryItem>();
        foreach (var post in posts.EnumerateArray())
        {
            if (post.ValueKind != JsonValueKind.Object || !post.TryGetProperty("id", out _))
                continue;
            var meta = DanbooruCatalog.ParsePost(post, danbooru.EndpointBase);
            results.Add(
                new PlatformGalleryItem(
                    ExternalId: meta.ExternalId,
                    Title: meta.Title,
                    Status: "Favorite",
                    Creator: meta.Creator,
                    Category: meta.Category,
                    SourceUri: meta.SourceUri,
                    Tags: meta.Tags,
                    ContentMd5: meta.ContentMd5,
                    CapturedAt: meta.CapturedAt
                )
            );
        }
        return results;
    }

    private static void ValidateCredentials(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException(
                "Danbooru requires credentials formatted as 'username:api_key'.",
                nameof(secret)
            );
        var sep = secret.IndexOf(':', StringComparison.Ordinal);
        if (sep <= 0 || sep >= secret.Length - 1)
            throw new ArgumentException("Format Danbooru credentials as 'username:api_key'.", nameof(secret));
    }
}
