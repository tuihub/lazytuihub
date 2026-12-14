using System.Net;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Audio;
using Microsoft.Extensions.Configuration;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal sealed class SteamAudioCatalog(SteamStoreClient client, IConfiguration config) : IAudioCatalog
{
    private const string Provider = "steam";
    private readonly string storeBase = (config["Audio:steam:Endpoint"] ?? "https://store.steampowered.com").TrimEnd(
        '/'
    );
    private readonly string locale =
        $"l={Uri.EscapeDataString(config["Games:steam:Language"] ?? "english")}&cc={Uri.EscapeDataString(config["Games:steam:Country"] ?? "US")}";

    public string ProviderId => Provider;
    public string DisplayName => "Steam Soundtracks";
    public bool IsAvailable => true;
    public string StatusDetail => "Official Steam Store soundtrack catalog";

    public async Task<AudioCatalogMetadata[]> SearchAsync(string query, CancellationToken token)
    {
        var response = await client.ReadAsync(
            new Uri($"{storeBase}/api/storesearch/?term={Uri.EscapeDataString(query)}&{locale}"),
            token
        );
        if (!response.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            return [];

        return items
            .EnumerateArray()
            .Where(item => item.TryGetProperty("id", out _) && item.TryGetProperty("name", out _))
            .Select(item =>
            {
                var id = item.GetProperty("id").GetRawText();
                return new AudioCatalogMetadata(
                    ProviderId: Provider,
                    ExternalId: id,
                    Title: item.GetProperty("name").GetString()!,
                    SourceUri: $"{storeBase}/app/{id}",
                    Category: "Soundtrack"
                );
            })
            .ToArray();
    }

    public async Task<AudioCatalogMetadata> LookupAsync(string externalId, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(externalId) || !externalId.All(char.IsAsciiDigit))
            throw new ArgumentException("Steam soundtrack ID must be numeric.", nameof(externalId));

        var response = await client.ReadAsync(
            new Uri($"{storeBase}/api/appdetails?appids={externalId}&{locale}"),
            token
        );
        if (!response.TryGetProperty(externalId, out var envelope) || !envelope.GetProperty("success").GetBoolean())
            throw new KeyNotFoundException($"Steam app '{externalId}' is unavailable.");

        var data = envelope.GetProperty("data");
        var releaseDate = data.TryGetProperty("release_date", out var dateObj) ? ReadText(dateObj, "date") : null;
        var publishers = ReadNames(data, "publishers");
        var developers = ReadNames(data, "developers");

        return new AudioCatalogMetadata(
            ProviderId: Provider,
            ExternalId: externalId,
            Title: data.GetProperty("name").GetString()!,
            SourceUri: $"{storeBase}/app/{externalId}",
            Summary: WebUtility.HtmlDecode(ReadText(data, "short_description")),
            ReleaseDate: releaseDate,
            Category: "Soundtrack",
            Circle: publishers?.FirstOrDefault(),
            Composer: developers?.FirstOrDefault()
        );
    }

    private static string[]? ReadNames(JsonElement row, string field) =>
        row.TryGetProperty(field, out var values) && values.ValueKind == JsonValueKind.Array
            ? values.Deserialize<string[]>()
            : null;

    private static string? ReadText(JsonElement row, string field) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(field, out var value) ? value.GetString() : null;
}
