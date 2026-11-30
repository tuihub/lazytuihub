using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Plugin.TuiHub.Games;
using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class GameInventoryTests
{
    [Fact]
    public async Task AccountsAndInstallationShareAWorkWithoutLosingEvidenceOnFailure()
    {
        var ct = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        using var platform = new GamePlatformFixture();
        using var http = new HttpClient(platform);
        await using var app = PluginTestHost.Create(workspace.Database, http, configure: services =>
            services.AddSingleton(
                new GameIdIndex(() =>
                    new MemoryStream("""{"entries":[{"steam":[324160],"bangumi":[13],"vndb":["v4"]}]}"""u8.ToArray())
                )
            )
        );
        var games = app.Services.GetRequiredService<GameLibrary>();
        var connections = app.Services.GetRequiredService<GameConnections>();
        var bgm = await connections.BindAsync("bangumi", "bgm-test", _ => throw new NotSupportedException(), ct);
        var vn = await connections.BindAsync("vndb", "vn-test", _ => throw new NotSupportedException(), ct);
        Assert.Equal("42", bgm.ExternalId);
        Assert.Equal("u123", vn.ExternalId);
        await connections.SyncAsync(bgm.Id, ct);
        await connections.SyncAsync(vn.Id, ct);
        var apps = Path.Combine(workspace.DirectoryPath, "steamapps");
        Directory.CreateDirectory(Path.Combine(apps, "common", "CLANNAD"));
        await File.WriteAllTextAsync(
            Path.Combine(apps, "appmanifest_324160.acf"),
            """
            "AppState" { "appid" "324160" "name" "CLANNAD" "installdir" "CLANNAD" "StateFlags" "4" }
            """,
            ct
        );
        await connections.ScanAsync("discover", apps, ct);
        await connections.ScanAsync("steam", apps, ct);
        var game = Assert.Single(games.Shelf());
        Assert.Equal((2, 1), (game.Accounts, game.Installations));
        var view = games.Show(game.Id);
        var operations = app.Services.GetRequiredService<GameOperations>();
        var inspector = await new LazyTuiHub.Plugin.TuiHub.Games.Desktop.GameWorkspace(operations).InspectAsync(
            game.Id,
            ct
        );
        var mapping = Assert.Single(
            inspector.Sections!.Single(section => section.Title == "Cross-catalog matches").Records
        );
        Assert.Equal(("Unique dataset match", "bangumi 13 ↔ steam 324160 ↔ vndb v4"), (mapping.Title, mapping.Text));
        var counts = games
            .Origins()
            .ToDictionary(origin => origin.Id, origin => origin.GameCount, StringComparer.Ordinal);
        Assert.Equal((1, 1), (counts[bgm.Id], counts[vn.Id]));
        Assert.Contains(view.Availability, a => a.Status == "Playing");
        Assert.Contains(view.Availability, a => a.Status == "Finished");
        Assert.Contains(view.Availability, a => a.Location == Path.Combine(apps, "common", "CLANNAD"));
        games.Import(new("bangumi", "13", "CLANNAD", "https://bgm.tv/subject/13", "Original"));
        games.SetField(game.Id, "Description", "Personal");
        platform.Interrupt = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => connections.SyncAsync(bgm.Id, ct));
        Assert.Equal(2, Assert.Single(games.Shelf()).Accounts);
        platform.Empty = true;
        await connections.SyncAsync(bgm.Id, ct);
        Assert.Equal((1, 1), (games.Shelf()[0].Accounts, games.Shelf()[0].Installations));
        Assert.Equal(0, games.Origins().Single(origin => origin.Id == bgm.Id).GameCount);
        games.Disconnect(vn.Id);
        Assert.Contains(games.Show(game.Id).Availability, a =>
            a.Status.Contains("disconnected", StringComparison.Ordinal)
        );
        Assert.Equal("Personal", games.Show(game.Id).Fields.Single(x => x.Name == "Description").Value);
        games.SetField(game.Id, "Description", null);
        Assert.Equal("Original", games.Show(game.Id).Fields.Single(x => x.Name == "Description").Value);
        games.Unlink(game.Id, "bangumi", "13");
        Assert.Empty(games.Show(game.Id).Sources);
        Assert.Empty(new DataCatalog(new(workspace.Database)).ReadRelations(new("bangumi.game", "13", "local")));
    }

    [Fact]
    public async Task TheSamePlatformIdentityHasIndependentBindingsInTwoAccounts()
    {
        using var workspace = new PluginWorkspace();
        using var fixture = new GamePlatformFixture();
        using var http = new HttpClient(fixture);
        var access = new ResourceAccess(false);
        await using var app = PluginTestHost.Create(workspace.Database, http, access: access);
        var games = app.Services.GetRequiredService<GameLibrary>();
        var connections = app.Services.GetRequiredService<GameConnections>();
        var ct = TestContext.Current.CancellationToken;
        string origin;
        using (access.Enter(new("Alice", "alice", () => [], true)))
        {
            var bound = await connections.BindAsync("bangumi", "bgm-test", _ => throw new NotSupportedException(), ct);
            await connections.SyncAsync(bound.Id, ct);
            origin = bound.Id;
        }
        using (access.Enter(new("Bob", "bob", () => [], true)))
        {
            Assert.Empty(games.Origins());
            Assert.Empty(games.Shelf());
            Assert.Throws<KeyNotFoundException>(() => games.Disconnect(origin));
            var bound = await connections.BindAsync("bangumi", "bgm-test", _ => throw new NotSupportedException(), ct);
            Assert.NotEqual(origin, bound.Id);
            games.Disconnect(bound.Id);
        }
        using (access.Enter(new("Alice", "alice", () => [], true)))
        {
            Assert.True(Assert.Single(games.Origins()).Connected);
            Assert.Equal(1, Assert.Single(games.Shelf()).Accounts);
        }
    }

    [Fact]
    public async Task AmbiguousEditionsWithTheSameTitleStaySeparateUntilAssigned()
    {
        var ct = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        using var fixture = new GamePlatformFixture();
        using var http = new HttpClient(fixture);
        await using var app = PluginTestHost.Create(workspace.Database, http, configure: services =>
            services.AddSingleton(
                new GameIdIndex(() =>
                    new MemoryStream("""{"entries":[{"bangumi":[13,14],"vndb":["v4"]}]}"""u8.ToArray())
                )
            )
        );
        var connections = app.Services.GetRequiredService<GameConnections>();
        var games = app.Services.GetRequiredService<GameLibrary>();
        var bgm = await connections.BindAsync("bangumi", "bgm-test", _ => throw new NotSupportedException(), ct);
        var vn = await connections.BindAsync("vndb", "vn-test", _ => throw new NotSupportedException(), ct);
        await connections.SyncAsync(bgm.Id, ct);
        var selected = Assert.Single(games.Shelf()).Id;
        await connections.SyncAsync(vn.Id, ct);
        Assert.Equal(2, games.Shelf().Count);
        games.Assign(vn.Id, "v4", selected);
        await connections.SyncAsync(vn.Id, ct);
        Assert.Equal(2, games.Show(selected).Availability.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SteamVerifiesBrowserAssertionAndDistinguishesHiddenFromEmptyLibrary(bool hostKey)
    {
        var ct = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        using var platform = new GamePlatformFixture();
        using var http = new HttpClient(platform);
        await using var app = PluginTestHost.Create(
            workspace.Database,
            http,
            configuration: new() { ["Games:steam:WebApiKey"] = hostKey ? "steam-test" : null }
        );
        var accounts = app.Services.GetRequiredService<GameConnections>();
        var login = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        var operations = app.Services.GetRequiredService<GameOperations>();
        var bind = operations.Bind(
            "steam",
            new SecretInput(() => hostKey ? throw new InvalidOperationException() : "steam-test"),
            new InteractionOutput(_ => { }, url => login.SetResult(new Uri(url))),
            ct
        );
        var url = await login.Task.WaitAsync(ct);
        var callback = QueryHelpers.ParseQuery(url.Query)["openid.return_to"].Single()!;
        var args = new Dictionary<string, string?>
        {
            ["openid.mode"] = "id_res",
            ["openid.op_endpoint"] = "https://steamcommunity.com/openid/login",
            ["openid.ns"] = "http://specs.openid.net/auth/2.0",
            ["openid.return_to"] = callback,
            ["openid.claimed_id"] = "https://steamcommunity.com/openid/id/76561198000000000",
            ["openid.identity"] = "https://steamcommunity.com/openid/id/76561198000000000",
            ["openid.signed"] = "op_endpoint,claimed_id,identity,return_to,response_nonce,assoc_handle",
            ["openid.response_nonce"] = "fixture",
            ["openid.assoc_handle"] = "fixture",
            ["openid.sig"] = "fixture",
        };
        using var browser = new HttpClient();
        using var reply = await browser.GetAsync(new Uri(QueryHelpers.AddQueryString(callback, args)), ct);
        reply.EnsureSuccessStatusCode();
        var origin = await bind;
        Assert.Equal("76561198000000000", origin.ExternalId);
        Assert.Equal("Test player", origin.Label);
        Assert.NotNull(origin.LastSync);
        var entry = Assert.Single(operations.Shelf(sort: "Recently played"));
        Assert.Equal(489, entry.TotalMinutes);
        var observation = Assert.Single(operations.Show(entry.Id).Availability);
        Assert.Equal(37, observation.Activity!.RecentMinutes);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), observation.Activity.LastPlayed);
        Assert.Equal(89, observation.Activity.PlatformMinutes["Steam Deck"]);
        Assert.False(observation.Activity.PlatformMinutes.ContainsKey("macOS"));
        var feed = Assert.Single(await operations.FollowNews(entry.Id, ct));
        Assert.Equal(1, await operations.FollowLibraryNews(origin.Id, ct));
        var subscriptions = await app.Services.GetRequiredService<IRssApi>().ListFeedsAsync(new(), ct);
        Assert.Equal(feed, Assert.Single(subscriptions.Feeds).Name);
        var articles = await app.Services.GetRequiredService<IArticleApi>().ListArticlesAsync(new(), ct);
        Assert.Equal("Update", Assert.Single(articles.Articles).Title);
        operations.Add("Local-only game");
        var scoped = operations.Shelf(connection: origin.Id);
        Assert.Equal(entry.Id, Assert.Single(scoped).Id);
        platform.Interrupt = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => accounts.SyncAsync(origin.Id, ct));
        var library = app.Services.GetRequiredService<GameLibrary>();
        Assert.Equal(489, Assert.Single(library.Shelf(origin.Id)).TotalMinutes);
        platform.Interrupt = false;
        platform.HidePlaytime = true;
        Assert.Equal(1, await accounts.SyncAsync(origin.Id, ct));
        Assert.Null(Assert.Single(library.Shelf(origin.Id)).TotalMinutes);
        platform.Empty = true;
        Assert.Equal(0, await accounts.SyncAsync(origin.Id, ct));
        Assert.Empty(library.Shelf(origin.Id));
        Assert.All(library.Shelf(), game => Assert.Equal(0, game.Accounts));
    }
}
