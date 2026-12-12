using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class GamesWebApiTests
{
    private const string Prefix = "/api/plugins/lazytuihub.plugin.tuihub.games";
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

            var overview = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/overview", Token);
            Assert.True(overview.GetProperty("permissions").GetProperty("canAdd").GetBoolean());
            var scanners = overview.GetProperty("scanners").EnumerateArray().ToArray();
            Assert.NotEmpty(scanners);
            Assert.All(scanners, scanner =>
            {
                Assert.False(string.IsNullOrWhiteSpace(scanner.GetProperty("id").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(scanner.GetProperty("name").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(scanner.GetProperty("description").GetString()));
            });

            using var addResp = await http.PostAsJsonAsync($"{Prefix}/games", new { title = "Hollow Knight" }, Token);
            Assert.Equal(HttpStatusCode.Created, addResp.StatusCode);
            var added = await addResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            var gameId = added.GetProperty("id").GetString()!;

            var shelf = await http.GetFromJsonAsync<JsonElement>(
                $"{Prefix}/shelf?query=hollow&scope=Needs%20match&sort=Title",
                Token
            );
            var shelfItem = Assert.Single(shelf.GetProperty("items").EnumerateArray());
            Assert.Equal(gameId, shelfItem.GetProperty("id").GetString());

            using var patchResp = await http.PatchAsJsonAsync(
                $"{Prefix}/games/{gameId}/fields",
                new
                {
                    title = "Hollow Knight: Voidheart",
                    categories = new[] { "Metroidvania" },
                    fields = new Dictionary<string, string?>
                    {
                        ["Description"] = "Explore Hallownest",
                        ["Developers"] = "Team Cherry",
                    },
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, patchResp.StatusCode);
            var detail = await patchResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal("Hollow Knight: Voidheart", detail.GetProperty("entry").GetProperty("title").GetString());
            Assert.Equal("Explore Hallownest", detail.GetProperty("overrides").GetProperty("Description").GetString());
            Assert.True(detail.GetProperty("canEdit").GetBoolean());

            using var restoreResp = await http.PatchAsJsonAsync(
                $"{Prefix}/games/{gameId}/fields",
                new { fields = new Dictionary<string, string?> { ["Description"] = null } },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, restoreResp.StatusCode);
            var restored = await restoreResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.False(restored.GetProperty("overrides").TryGetProperty("Description", out _));

            using var scanResp = await http.PostAsJsonAsync(
                $"{Prefix}/scan",
                new { scanner = "folder", root = gamesRoot },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);
            var summary = await scanResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(1, summary.GetProperty("found").GetInt32());

            var afterScan = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/overview", Token);
            var origin = Assert.Single(afterScan.GetProperty("origins").EnumerateArray());
            var originId = origin.GetProperty("id").GetString()!;
            Assert.Equal(1, origin.GetProperty("count").GetInt32());

            var installedShelf = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/shelf?scope=Installed", Token);
            var installed = Assert.Single(installedShelf.GetProperty("items").EnumerateArray());
            var installedId = installed.GetProperty("id").GetString()!;

            var installedDetail = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/games/{installedId}", Token);
            Assert.False(installedDetail.TryGetProperty("installations", out _));
            var installation = Assert.Single(installedDetail.GetProperty("availability").EnumerateArray(), item =>
                item.TryGetProperty("location", out var location) && location.ValueKind == JsonValueKind.String
            );
            var evidence = installation.GetProperty("location").GetString()!;

            using var assignResp = await http.PostAsJsonAsync(
                $"{Prefix}/observations/assign",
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
                $"{Prefix}/observations/split",
                new
                {
                    connection = originId,
                    evidence,
                    title = "Celeste Split",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.Created, splitResp.StatusCode);

            using var disconnectResp = await http.DeleteAsync($"{Prefix}/connections/{originId}", Token);
            Assert.Equal(HttpStatusCode.OK, disconnectResp.StatusCode);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }
}
