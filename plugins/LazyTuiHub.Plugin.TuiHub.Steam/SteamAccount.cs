using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Games;
using Microsoft.Extensions.Configuration;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal sealed class SteamAccount(IConfiguration config) : GameAccountProvider
{
    public override string Id => "steam";
    public override Uri SignInPage { get; } = new("https://steamcommunity.com/dev/apikey");
    public override bool UsesToken => string.IsNullOrWhiteSpace(config["Games:steam:WebApiKey"]);
    public override string CredentialLabel => "Steam Web API key";
    public override bool SyncOnConnect => true;

    protected override void ApplyCredentials(HttpRequestMessage request, string secret) =>
        request.Headers.Add("x-webapi-key", secret);

    private string WebKey(string secret)
    {
        var key = string.IsNullOrWhiteSpace(secret) ? config["Games:steam:WebApiKey"] : secret;
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException(
                "Enter a personal Steam Web API key when connecting, or configure Games:steam:WebApiKey on the host."
            );
        return key;
    }

    public override async Task<PlatformIdentity> IdentifyAsync(
        HttpClient client,
        string secret,
        Action<Uri> showBrowser,
        CancellationToken token
    )
    {
        var key = WebKey(secret);
        var id = await SteamSignIn.AuthenticateAsync(client, showBrowser, token);
        try
        {
            var profile = await ReadAsync(
                client,
                new Uri($"https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v2/?steamids={id}"),
                key,
                null,
                token
            );
            return new(id, ProfileName(profile, id) ?? id);
        }
        catch (Exception error)
            when (error is HttpRequestException or OperationCanceledException && !token.IsCancellationRequested)
        {
            // OpenID already verified the SteamID. Profile visibility is independent of library access.
            return new(id, id);
        }
    }

    private static string? ProfileName(JsonElement profile, string id)
    {
        if (
            !profile.TryGetProperty("response", out var response)
            || !response.TryGetProperty("players", out var players)
            || players.ValueKind != JsonValueKind.Array
        )
            return null;
        foreach (var player in players.EnumerateArray())
            if (
                player.TryGetProperty("steamid", out var steamId)
                && steamId.ValueEquals(id)
                && player.TryGetProperty("personaname", out var name)
                && !string.IsNullOrWhiteSpace(name.GetString())
            )
                return name.GetString();
        return null;
    }

    public override async Task<IReadOnlyList<PlatformGame>> LibraryAsync(
        HttpClient client,
        string id,
        string secret,
        CancellationToken token
    )
    {
        var key = WebKey(secret);
        var language = Uri.EscapeDataString(config["Games:steam:Language"] ?? "english");
        var url = new Uri(
            $"https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?steamid={Uri.EscapeDataString(id)}&include_appinfo=1&include_played_free_games=1&skip_unvetted_apps=0&language={language}"
        );
        var json = await ReadAsync(client, url, key, null, token);
        var response = json.GetProperty("response");
        if (!response.TryGetProperty("game_count", out var count))
            throw new InvalidOperationException(
                "Steam did not disclose this library. Check Game details privacy in Steam."
            );
        var expected = count.GetInt32();
        if (!response.TryGetProperty("games", out var rows) && expected == 0)
            return [];
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() != expected)
            throw new InvalidDataException("Steam returned an incomplete library.");
        return rows.EnumerateArray().Select(ReadGame).ToArray();
    }

    private static PlatformGame ReadGame(JsonElement row)
    {
        var id = row.GetProperty("appid").GetUInt32().ToString(CultureInfo.InvariantCulture);
        var title = row.TryGetProperty("name", out var name) ? name.GetString() : null;
        var icon = row.TryGetProperty("img_icon_url", out var image) ? image.GetString() : null;
        var minutes = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var (platform, field) in PlatformFields)
            if (Number(row, field) is { } time)
                minutes.Add(platform, time);
        var last = Number(row, "rtime_last_played");
        var activity = new GameActivity(
            Number(row, "playtime_forever"),
            Number(row, "playtime_2weeks"),
            last is > 0 ? DateTimeOffset.FromUnixTimeSeconds(last.Value) : null,
            minutes,
            string.IsNullOrEmpty(icon)
                ? null
                : $"https://media.steampowered.com/steamcommunity/public/images/apps/{id}/{Uri.EscapeDataString(icon)}.jpg"
        );
        return new(
            id,
            string.IsNullOrWhiteSpace(title) ? $"Steam App {id}" : title,
            row.TryGetProperty("family_shared", out var shared) && shared.ValueKind == JsonValueKind.True
                ? "Steam Family Sharing"
                : "In Steam library",
            Activity: activity
        );
    }

    private static readonly (string Platform, string Field)[] PlatformFields =
    [
        ("Windows", "playtime_windows_forever"),
        ("macOS", "playtime_mac_forever"),
        ("Linux", "playtime_linux_forever"),
        ("Steam Deck", "playtime_deck_forever"),
    ];

    private static long? Number(JsonElement row, string field) =>
        row.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt64() : null;
}
