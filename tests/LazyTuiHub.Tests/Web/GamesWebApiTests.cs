using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class GamesWebApiTests
{
    private const string Prefix = "/api/plugins/lazytuihub.plugin.tuihub.games/v1";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GamesEndpointsSupportOverviewShelfCurationFieldOverridesAndFolderScanning()
    {
        using var workspace = new PluginWorkspace();
        var gamesRoot = Path.Combine(workspace.DirectoryPath, "installed-games");
        var sampleGame = Path.Combine(gamesRoot, "Celeste");
        Directory.CreateDirectory(sampleGame);
        await File.WriteAllTextAsync(Path.Combine(sampleGame, "Celeste.exe"), "stub", Token);

        await using var app = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
        ]);
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };

            var library = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/library:inspect", Token);
            Assert.True(library.GetProperty("permissions").GetProperty("canAdd").GetBoolean());
            var scanners = library.GetProperty("scanners").EnumerateArray().ToArray();
            Assert.NotEmpty(scanners);
            Assert.All(scanners, scanner =>
            {
                Assert.False(string.IsNullOrWhiteSpace(scanner.GetProperty("id").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(scanner.GetProperty("displayName").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(scanner.GetProperty("description").GetString()));
            });

            using var addResp = await http.PostAsJsonAsync(
                $"{Prefix}/games:addGame",
                new { title = "Hollow Knight" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addResp.StatusCode);
            var added = await addResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            var gameId = added.GetProperty("entry").GetProperty("id").GetString()!;

            var shelf = await http.GetFromJsonAsync<JsonElement>(
                $"{Prefix}/shelf:query?query=hollow&scope=Needs%20match&sort=Title",
                Token
            );
            var shelfItem = Assert.Single(shelf.GetProperty("items").EnumerateArray());
            Assert.Equal(gameId, shelfItem.GetProperty("id").GetString());

            using var editResp = await http.PostAsJsonAsync(
                $"{Prefix}/games/{gameId}:editGameMetadata",
                new
                {
                    title = "Hollow Knight: Voidheart",
                    replaceCategories = true,
                    categories = new[] { "Metroidvania" },
                    setFields = new Dictionary<string, string>
                    {
                        ["Description"] = "Explore Hallownest",
                        ["Developers"] = "Team Cherry",
                    },
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);
            var detail = (await editResp.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("game");
            Assert.Equal("Hollow Knight: Voidheart", detail.GetProperty("entry").GetProperty("title").GetString());
            Assert.Equal("Explore Hallownest", detail.GetProperty("overrides").GetProperty("Description").GetString());
            Assert.True(detail.GetProperty("canEdit").GetBoolean());

            using var restoreResp = await http.PostAsJsonAsync(
                $"{Prefix}/games/{gameId}:editGameMetadata",
                new { clearFields = new[] { "Description" } },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, restoreResp.StatusCode);
            var restored = (await restoreResp.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("game");
            Assert.False(
                restored.TryGetProperty("overrides", out var restoredOverrides)
                    && restoredOverrides.TryGetProperty("Description", out _)
            );

            using var scanResp = await http.PostAsJsonAsync(
                $"{Prefix}/installations:scan",
                new { scanner = "folder", root = gamesRoot },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);
            var summary = await scanResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(1, summary.GetProperty("foundCount").GetInt32());

            var afterScan = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/library:inspect", Token);
            var origin = Assert.Single(afterScan.GetProperty("origins").EnumerateArray());
            var originId = origin.GetProperty("id").GetString()!;
            Assert.Equal(1, origin.GetProperty("gameCount").GetInt32());

            var installedShelf = await http.GetFromJsonAsync<JsonElement>(
                $"{Prefix}/shelf:query?scope=Installed",
                Token
            );
            var installed = Assert.Single(installedShelf.GetProperty("items").EnumerateArray());
            var installedId = installed.GetProperty("id").GetString()!;

            var installedDetail = (
                await http.GetFromJsonAsync<JsonElement>($"{Prefix}/games/{installedId}:inspectGame", Token)
            ).GetProperty("game");
            Assert.False(installedDetail.TryGetProperty("installations", out _));
            var installation = Assert.Single(installedDetail.GetProperty("availability").EnumerateArray(), item =>
                item.TryGetProperty("location", out var location) && location.ValueKind == JsonValueKind.String
            );
            var evidence = installation.GetProperty("location").GetString()!;

            using var assignResp = await http.PostAsJsonAsync(
                $"{Prefix}/observations:assignObservation",
                new
                {
                    connection = originId,
                    evidence,
                    gameId,
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, assignResp.StatusCode);

            using var splitResp = await http.PostAsJsonAsync(
                $"{Prefix}/observations:splitObservation",
                new
                {
                    connection = originId,
                    evidence,
                    title = "Celeste Split",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, splitResp.StatusCode);

            using var disconnectResp = await http.PostAsJsonAsync(
                $"{Prefix}/connections/{originId}:disconnectConnection",
                new { },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, disconnectResp.StatusCode);
            var disconnected = await disconnectResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.True(disconnected.GetProperty("disconnected").GetBoolean());
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }
}
