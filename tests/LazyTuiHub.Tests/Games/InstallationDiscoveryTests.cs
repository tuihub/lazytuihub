using System.Text;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Games;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class InstallationDiscoveryTests
{
    public static TheoryData<string> Cases()
    {
        using var file = typeof(InstallationDiscoveryTests).Assembly.GetManifestResourceStream(
            "game_detection_cases.json"
        )!;
        using var json = JsonDocument.Parse(file);
        return new(json.RootElement.EnumerateArray().Select(item => item.GetRawText()));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void RecognizesPortableDirectoryTree(string fixture)
    {
        using var workspace = new PluginWorkspace();
        using var json = JsonDocument.Parse(fixture);
        var example = json.RootElement;
        var root = Path.Combine(workspace.DirectoryPath, example.GetProperty("name").GetString()!);
        foreach (var field in example.GetProperty("files").EnumerateObject())
        {
            var path = Path.Combine(root, field.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var value = field.Value.GetString()!;
            File.WriteAllBytes(
                path,
                value.StartsWith("hex:", StringComparison.Ordinal)
                    ? Convert.FromHexString(value[4..])
                    : Encoding.UTF8.GetBytes(value)
            );
        }
        var rules = DetectionRules.Bundled;
        if (example.TryGetProperty("rules", out var inline))
        {
            using var input = new MemoryStream(Encoding.UTF8.GetBytes(inline.GetRawText()));
            rules = DetectionRules.Read(input);
        }
        var scan = new DiscoveryScanner(rules).Scan(root, TestContext.Current.CancellationToken);
        Assert.Empty(scan.Unreadable);
        var expected = example.GetProperty("games").EnumerateArray().ToArray();
        Assert.Equal(expected.Length, scan.Games.Count);
        foreach (var (row, game) in expected.Zip(scan.Games))
        {
            var info = Assert.IsType<InstallationEvidence>(game.Installation);
            Assert.Equal(
                row.GetProperty("root").GetString(),
                Path.GetRelativePath(root, game.Path!).Replace(Path.DirectorySeparatorChar, '/')
            );
            Assert.Equal(row.GetProperty("title").GetString(), game.Title);
            Assert.Equal(row.GetProperty("engine").GetString(), info.Engine);
            Assert.Equal(row.GetProperty("entries").EnumerateArray().Select(entry => entry.GetString()), info.Entries);
            Assert.Equal(row.TryGetProperty("titleFile", out var title) ? title.GetString() : null, info.TitleFile);
            Assert.Equal(row.TryGetProperty("store", out var store) ? store.GetString() : null, info.Store);
            Assert.Equal(row.TryGetProperty("external", out var id) ? id.GetString() : game.Path, game.Id);
            Assert.Equal(row.TryGetProperty("rule", out var rule) ? rule.GetString() : null, info.Rule);
            var hints = row.TryGetProperty("hints", out var hint)
                ? hint.Deserialize<Dictionary<string, string>>()
                : null;
            Assert.Equal(
                hints?.OrderBy(pair => pair.Key, StringComparer.Ordinal),
                info.Hints?.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            );
            if (row.TryGetProperty("signals", out var signals))
                Assert.Equal(signals.EnumerateArray().Select(item => item.GetString()), info.Signals);
            Assert.NotEmpty(info.Signals);
        }
    }

    [Theory]
    [InlineData("steam")]
    [InlineData("discover")]
    public async Task ReconcilesOverlappingRootsAndPreservesUserAssignments(string first)
    {
        var token = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient(new GamePlatformFixture());
        await using var app = PluginTestHost.Create(workspace.Database, http);
        var connections = app.Services.GetRequiredService<GameConnections>();
        var games = app.Services.GetRequiredService<GameLibrary>();
        var root = Path.Combine(workspace.DirectoryPath, "disk");
        var apps = Path.Combine(root, "steamapps");
        var main = Path.Combine(apps, "common", "StoreGame");
        MakeGame(main);
        MakeGame(Path.Combine(main, "Bonus"));
        var copy = Path.Combine(root, "Archives", "Copy");
        MakeGame(copy);
        File.WriteAllText(Path.Combine(copy, "steam_appid.txt"), "123");
        var manifest = Path.Combine(apps, "appmanifest_123.acf");
        const string receipt =
            """ "AppState" { "appid" "123" "name" "Gem" "installdir" "StoreGame" "StateFlags" "4" } """;
        File.WriteAllText(manifest, receipt);
        await connections.ScanAsync(first, first == "steam" ? apps : root, token);
        await connections.ScanAsync("discover", root, token);
        await connections.ScanAsync("steam", apps, token);
        await connections.ScanAsync("discover", main, token);
        Assert.Equal(0, (await connections.ScanAsync("discover", Path.Combine(main, "Bonus"), token)).Found);
        var shelf = games.Shelf();
        Assert.Equal(2, shelf.Count);
        Assert.All(shelf, game => Assert.Equal(("Gem", 1), (game.Title, game.Installations)));
        var views = shelf.Select(game => (game.Id, Source: Assert.Single(games.Show(game.Id).Availability))).ToArray();
        var store = Assert.Single(views, v => v.Source.Provider == "steam");
        Assert.Equal(("123", main), (store.Source.SourceId, store.Source.Location));
        var weak = Assert.Single(views, v => v.Source.Location == copy);
        Assert.Equal("123", weak.Source.Installation!.Hints!["steam"]);
        var expectedExternalId = Environment.MachineName + "/" + root;
        var origin = games.Origins().Single(o => o.Provider == "discover" && o.ExternalId == expectedExternalId);
        var curation = app.Services.GetRequiredService<GameCuration>();
        var operations = app.Services.GetRequiredService<GameOperations>();
        Assert.True(curation.HasNews(origin));
        Assert.Equal(1, await operations.FollowLibraryNews(origin.Id, token, refresh: false));
        games.Assign(store.Source.Origin, main, weak.Id);
        await connections.ScanAsync("discover", root, token);
        await connections.ScanAsync("steam", apps, token);
        Assert.Equal(2, games.Show(weak.Id).Availability.Count);
        Assert.Empty(games.Show(store.Id).Availability);
        MakeGame(Path.Combine(root, "New"));
        using (File.Open(manifest, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal([apps], (await connections.ScanAsync("discover", root, token)).Unreadable);
        }
        File.WriteAllText(manifest, "incomplete");
        var fallback = await connections.ScanAsync("discover", root, token);
        Assert.Empty(fallback.Unreadable);
        Assert.Equal(3, fallback.Found);
        Assert.Equal(3, games.Shelf(origin.Id).Sum(g => g.Installations));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            connections.ScanAsync("discover", root, new CancellationToken(true))
        );
        var moved = root + "-offline";
        Directory.Move(root, moved);
        await Assert.ThrowsAnyAsync<IOException>(() => connections.ScanAsync("discover", root, token));
        Assert.Equal(3, games.Shelf(origin.Id).Sum(g => g.Installations));
        Directory.Move(moved, root);
        File.WriteAllText(manifest, receipt);
        Directory.Delete(copy, recursive: true);
        Assert.Equal(2, (await connections.ScanAsync("discover", root, token)).Found);
        Assert.Equal(2, games.Shelf(origin.Id).Sum(g => g.Installations));
    }

    [Fact]
    public async Task SteamRescanReplacesOnlyVerifiedInstallations()
    {
        var token = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient(new GamePlatformFixture());
        await using var app = PluginTestHost.Create(workspace.Database, http);
        var connections = app.Services.GetRequiredService<GameConnections>();
        var games = app.Services.GetRequiredService<GameLibrary>();
        var apps = Directory.CreateDirectory(Path.Combine(workspace.DirectoryPath, "steamapps")).FullName;
        var second = Path.Combine(workspace.DirectoryPath, "second");
        var offline = Path.Combine(workspace.DirectoryPath, "offline");
        var folders = Path.Combine(apps, "libraryfolders.vdf");
        var libraries = $$"""
            "libraryfolders" {
                "1" { "path" {{JsonSerializer.Serialize(second)}} }
                "2" { "path" {{JsonSerializer.Serialize(offline)}} }
            }
            """;
        File.WriteAllText(folders, libraries);
        var updating = Install(apps, "101");
        var removed = Install(apps, "102");
        var otherCopy = Install(Path.Combine(second, "steamapps"), "101");
        var detached = Install(Path.Combine(offline, "steamapps"), "103");
        await connections.ScanAsync("steam", apps, token);
        var before = Locations();
        Assert.Equal(4, before.Count);

        File.WriteAllText(updating.Manifest, "\"AppState\" {");
        File.Delete(removed.Manifest);
        File.Delete(otherCopy.Manifest);
        Directory.Move(offline, offline + "-detached");
        var added = Install(apps, "104");
        File.WriteAllText(folders, libraries[..^1]);
        await Assert.ThrowsAsync<InvalidDataException>(() => connections.ScanAsync("steam", apps, token));
        Assert.Equal(before, Locations());

        File.WriteAllText(folders, libraries);
        var scan = await connections.ScanAsync("steam", apps, token);
        Assert.Equivalent(
            new[] { updating.Manifest, Path.Combine(offline, "steamapps") },
            scan.Unreadable,
            strict: true
        );
        Assert.Equivalent(new[] { updating.Path, detached.Path, added.Path }, Locations(), strict: true);

        HashSet<string> Locations() =>
            games
                .Shelf()
                .SelectMany(game => games.Show(game.Id).Availability)
                .Select(item => item.Location!)
                .ToHashSet(StringComparer.Ordinal);
    }

    private static (string Manifest, string Path) Install(string apps, string id)
    {
        var manifest = Path.Combine(apps, $"appmanifest_{id}.acf");
        var path = Directory.CreateDirectory(Path.Combine(apps, "common", id)).FullName;
        File.WriteAllText(
            manifest,
            $$""" "AppState" { "appid" "{{id}}" "name" "Game {{id}}" "installdir" "{{id}}" "StateFlags" "4" } """
        );
        return (manifest, path);
    }

    private static void MakeGame(string root)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "Gem.exe"), string.Empty);
        File.WriteAllText(Path.Combine(root, "Gem.pck"), "GDPC");
    }
}
