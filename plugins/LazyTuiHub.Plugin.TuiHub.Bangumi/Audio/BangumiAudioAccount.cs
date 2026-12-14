using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Audio;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Bangumi;

internal sealed class BangumiAudioAccount(string? apiEndpoint = null) : AudioAccountProvider
{
    private const int MusicSubjectType = 3;
    private const int PageSize = 50;

    private readonly Uri apiBase = ResolveApiBase(apiEndpoint);

    private static Uri ResolveApiBase(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return new("https://api.bgm.tv/v0/");
        var trimmed = endpoint.TrimEnd('/');
        return new($"{trimmed}/");
    }

    public override string Id => "bangumi";
    public override string DisplayName => "Bangumi Music";
    public override Uri SignInPage { get; } = new("https://next.bgm.tv/demo/access-token");
    public override string CredentialLabel => "Bangumi Personal Access Token";

    public override async Task<PlatformAudioIdentity> IdentifyAsync(
        HttpClient client,
        string secret,
        CancellationToken token
    )
    {
        var profile = await GetJsonAsync(client, new Uri(apiBase, "me"), secret, token);
        var accountId = profile.GetProperty("id").GetInt64().ToString(CultureInfo.InvariantCulture);
        var nickname = profile.TryGetProperty("nickname", out var nick) ? nick.GetString() : null;
        var username = profile.TryGetProperty("username", out var user) ? user.GetString() : null;
        return new PlatformAudioIdentity(accountId, nickname ?? username ?? accountId);
    }

    public override async Task<IReadOnlyList<PlatformAudioWork>> LibraryAsync(
        HttpClient client,
        string externalAccountId,
        string secret,
        CancellationToken token
    )
    {
        var profile = await GetJsonAsync(client, new Uri(apiBase, "me"), secret, token);
        var actualId = profile.GetProperty("id").GetRawText();
        if (!string.Equals(actualId, externalAccountId, StringComparison.Ordinal))
            throw new InvalidOperationException("Reconnect the Bangumi account.");

        var username = profile.GetProperty("username").GetString()!;
        var works = new List<PlatformAudioWork>();

        while (true)
        {
            var path = string.Create(
                CultureInfo.InvariantCulture,
                $"users/{Uri.EscapeDataString(username)}/collections?subject_type={MusicSubjectType}&limit={PageSize}&offset={works.Count}"
            );
            var page = await GetJsonAsync(client, new Uri(apiBase, path), secret, token);
            var rows = page.GetProperty("data");
            foreach (var row in rows.EnumerateArray())
                works.Add(ParseCollectionEntry(row));

            var total = page.TryGetProperty("total", out var totalProp) ? totalProp.GetInt32() : works.Count;
            if (works.Count >= total)
                return works;
            if (rows.GetArrayLength() == 0)
                throw new InvalidDataException("Bangumi music collection pagination ended early.");
        }
    }

    private static PlatformAudioWork ParseCollectionEntry(JsonElement row)
    {
        var subjectId = row.GetProperty("subject_id").GetRawText();
        var subject = row.GetProperty("subject");
        var title = subject.GetProperty("name").GetString() ?? $"Bangumi #{subjectId}";
        var altTitle =
            subject.TryGetProperty("name_cn", out var cn) && cn.ValueKind == JsonValueKind.String
                ? cn.GetString()
                : null;
        var releaseDate =
            subject.TryGetProperty("date", out var dt) && dt.ValueKind == JsonValueKind.String ? dt.GetString() : null;
        var status = row.TryGetProperty("type", out var typeProp) ? MapStatus(typeProp.GetInt32()) : "Collected";
        var tags = ReadTags(row);

        return new PlatformAudioWork(
            ExternalId: subjectId,
            Title: title,
            Status: status,
            AltTitle: string.IsNullOrWhiteSpace(altTitle) ? null : altTitle,
            ReleaseDate: string.IsNullOrWhiteSpace(releaseDate) ? null : releaseDate,
            SourceUri: $"https://bgm.tv/subject/{subjectId}",
            Tags: tags
        );
    }

    private static string[]? ReadTags(JsonElement row)
    {
        if (!row.TryGetProperty("tags", out var tagArray) || tagArray.ValueKind != JsonValueKind.Array)
            return null;
        var tags = tagArray
            .EnumerateArray()
            .Where(el => el.ValueKind == JsonValueKind.String)
            .Select(el => el.GetString()!.Trim())
            .Where(s => s.Length > 0)
            .ToArray();
        return tags.Length > 0 ? tags : null;
    }

    private static async Task<JsonElement> GetJsonAsync(
        HttpClient client,
        Uri uri,
        string secret,
        CancellationToken token
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret.Trim());
        request.Headers.UserAgent.ParseAdd(PluginHttpIdentity.UserAgent);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        return doc.RootElement.Clone();
    }

    private enum MusicCollectionStatus
    {
        Wishlist = 1,
        Completed = 2,
        Listening = 3,
        OnHold = 4,
        Dropped = 5,
    }

    private static string MapStatus(int typeCode) =>
        (MusicCollectionStatus)typeCode switch
        {
            MusicCollectionStatus.OnHold => "On hold",
            var status when Enum.IsDefined(status) => status.ToString(),
            _ => "Collected",
        };
}
