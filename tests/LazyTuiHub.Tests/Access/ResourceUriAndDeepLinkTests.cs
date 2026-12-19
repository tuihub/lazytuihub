using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class ResourceUriAndDeepLinkTests
{
    private const string ArticlesPluginId = "lazytuihub.plugin.tuihub.articles";
    private const string RssPluginId = "lazytuihub.plugin.tuihub.rss";
    private const string GamesPluginId = "lazytuihub.plugin.tuihub.games";
    private const string CalendarPluginId = "lazytuihub.plugin.tuihub.calendar";
    private const string GalleryPluginId = "lazytuihub.plugin.tuihub.gallery";
    private const string AudioPluginId = "lazytuihub.plugin.tuihub.audio";
    private const string CalendarPrefix = "/api/plugins/lazytuihub.plugin.tuihub.calendar/v1";
    private const string GalleryPrefix = "/api/plugins/lazytuihub.plugin.tuihub.gallery/v1";
    private const string AudioPrefix = "/api/plugins/lazytuihub.plugin.tuihub.audio/v1";
    private const string RssPrefix = "/api/plugins/lazytuihub.plugin.tuihub.rss/v1";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void CanonicalRfc3986ValidationAndThirdPartySubpathsWorkAsSpecified()
    {
        Assert.Equal("lazytuihub://local", ResourceUri.SpaceRoot("local"));
        Assert.Equal("lazytuihub://archive-2/tuihub.games", ResourceUri.PluginInSpace(GamesPluginId, "archive-2"));
        Assert.Equal(
            "lazytuihub://local/tuihub.gallery/items/it-1",
            ResourceUri.InSpace(GalleryPluginId, "local", "items", "it-1")
        );
        Assert.Equal(
            "lazytuihub://local/tuihub.audio/works/wk-1",
            ResourceUri.InSpace(AudioPluginId, "local", "works", "wk-1")
        );
        Assert.Equal(GamesPluginId, ResourceUri.PluginIdFromKey(ResourceUri.PluginKey(GamesPluginId)));

        // Third-party plugins may use arbitrary RFC 3986 subpaths including UTF-8 and sub-delims.
        var thirdPartyUri = ResourceUri.InSpace(
            "lazytuihub.plugin.acme.notes",
            "local",
            "vault",
            "a(1)",
            "中文",
            "v1:draft"
        );
        Assert.Equal("lazytuihub://local/acme.notes/vault/a%281%29/%E4%B8%AD%E6%96%87/v1%3Adraft", thirdPartyUri);
        Assert.Equal(thirdPartyUri, ResourceUri.Canonical(thirdPartyUri));
        Assert.Equal(["local", "acme.notes", "vault", "a(1)", "中文", "v1:draft"], ResourceUri.Segments(thirdPartyUri));

        // Legacy URI upgrades remain deterministic.
        Assert.True(
            ResourceUri.TryUpgradeLegacyUri(
                "lazytuihub://accounts/local/lazytuihub.plugin.tuihub.games/games/g1",
                out var upgradedGame,
                out var impliedGameMode
            )
        );
        Assert.Equal("lazytuihub://local/tuihub.games/games/g1", upgradedGame);
        Assert.Equal(AccessMode.None, impliedGameMode);

        Assert.True(
            ResourceUri.TryUpgradeLegacyUri("lazytuihub://core/system/accounts", out var upgradedSpaces, out _)
        );
        Assert.Equal("lazytuihub://core/system/spaces", upgradedSpaces);

        // Invalid space IDs.
        string[] invalidSpaces =
        [
            "",
            "core",
            "system",
            "bad_space",
            "bad.space",
            "BadUpper",
            "-leading",
            "trailing-",
            new string('a', 64),
        ];
        foreach (var badSpace in invalidSpaces)
            Assert.False(ResourceUri.IsSpaceId(badSpace), $"Space '{badSpace}' should be rejected.");

        // Invalid canonical URIs: >2048 chars, query/fragment, userinfo/port, encoded slash, dot segments,
        // empty segments, non-canonical percent-encoding, double-prefixed or single-label plugin keys.
        var overLength = "lazytuihub://local/acme.notes/" + new string('x', ResourceUri.MaxUriLength);
        string[] invalidCanonicalUris =
        [
            overLength,
            "lazytuihub://local/tuihub.games/games/1?node=primary",
            "lazytuihub://local/tuihub.games/games/1#section",
            "lazytuihub://user@local/tuihub.games/games/1",
            "lazytuihub://local:5170/tuihub.games/games/1",
            "lazytuihub://local/tuihub.games/games/a%2Fb",
            "lazytuihub://local/tuihub.games/games/a%2fb",
            "lazytuihub://local/tuihub.games/./games",
            "lazytuihub://local/tuihub.games/../games",
            "lazytuihub://local/tuihub.games//games",
            "lazytuihub://local/acme.notes/v1%3adraft",
            "lazytuihub://local/acme.notes/%41bc",
            "lazytuihub://local/acme.notes/a(1)",
            "lazytuihub://local/lazytuihub.plugin.tuihub.games/games/1",
            "lazytuihub://local/games/items/1",
            "lazytuihub://core_bad/tuihub.games/games/1",
            "lazytuihub://system/tuihub.games/games/1",
        ];
        foreach (var badUri in invalidCanonicalUris)
            Assert.Throws<ArgumentException>(() => ResourceUri.Canonical(badUri));

        // DeepLink parsing strips optional ?node= and view-hint ?query cleanly.
        var parsed = ResourceUri.ParseDeepLink(
            "lazytuihub://local/tuihub.calendar/calendars/c1/events/e1?node=nas-home&date=2026-12-20#focus"
        );
        Assert.Equal("lazytuihub://local/tuihub.calendar/calendars/c1/events/e1", parsed.CanonicalUri);
        Assert.Equal("local", parsed.Authority);
        Assert.Equal(["tuihub.calendar", "calendars", "c1", "events", "e1"], parsed.PathSegments);
        Assert.Equal("nas-home", parsed.TargetNode);
        Assert.Equal("2026-12-20", parsed.QueryParameters["date"]);
        Assert.Equal("focus", parsed.Fragment);
    }

    [Fact]
    public async Task ValidateContributionsRejectsForeignPluginPrefixesOnPagesBrowseAndNodes()
    {
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        var location = typeof(ForeignPagePlugin).Assembly.Location;

        PluginSpec[] specs =
        [
            new(
                "lazytuihub.plugin.tests.foreign-page",
                "ForeignPage",
                location,
                new(typeof(ForeignPagePlugin).FullName)
            ),
            new(
                "lazytuihub.plugin.tests.foreign-browse",
                "ForeignBrowse",
                location,
                new(typeof(ForeignBrowsePlugin).FullName)
            ),
            new(
                "lazytuihub.plugin.tests.foreign-node",
                "ForeignNode",
                location,
                new(typeof(ForeignNodePlugin).FullName)
            ),
        ];

        await using var app = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: specs);
        var runtime = app.Services.GetRequiredService<PluginRuntime>();
        var views = runtime.List().ToDictionary(view => view.Saved.Spec.Id, StringComparer.Ordinal);

        foreach (var spec in specs)
        {
            Assert.Equal("failed", views[spec.Id].Activation);
            Assert.Contains("foreign plugin", views[spec.Id].Reason, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task DeepLinkResolutionHandlesOfficialPluginsAndGatesRssReaderLinksOnArticlesEnablement()
    {
        using var workspace = new PluginWorkspace();
        await using (
            var app = ApplicationHost.Create([
                "--urls=http://127.0.0.1:0",
                $"--database={workspace.Database}",
                $"--plugin-directory={workspace.Plugins}",
            ])
        )
        {
            await app.StartAsync(Token);
            try
            {
                var runtime = app.Services.GetRequiredService<PluginRuntime>();

                Assert.True(
                    runtime.TryResolveResourceLink(
                        "lazytuihub://local/tuihub.games/games/g-42?node=primary",
                        out var gameParsed,
                        out var gameView
                    )
                );
                Assert.Equal("primary", gameParsed.TargetNode);
                Assert.Equal($"/plugins/{GamesPluginId}/games/all?game=g-42", gameView);

                Assert.True(
                    runtime.TryResolveResourceLink(
                        "lazytuihub://local/tuihub.calendar/calendars/cal-1/events/ev-9?date=2026-12-20",
                        out _,
                        out var calWithDate
                    )
                );
                Assert.Equal(
                    $"/plugins/{CalendarPluginId}/calendar?event=calendars%2Fcal-1%2Fevents%2Fev-9&date=2026-12-20",
                    calWithDate
                );

                Assert.True(
                    runtime.TryResolveResourceLink(
                        "lazytuihub://local/tuihub.calendar/calendars/cal-1/events/ev-9",
                        out _,
                        out var calWithoutDate
                    )
                );
                Assert.Equal(
                    $"/plugins/{CalendarPluginId}/calendar?event=calendars%2Fcal-1%2Fevents%2Fev-9",
                    calWithoutDate
                );

                Assert.True(
                    runtime.TryResolveResourceLink("lazytuihub://local/tuihub.rss/feeds/feed-7", out _, out var rssView)
                );
                Assert.Equal($"/plugins/{ArticlesPluginId}/reader/feeds/feed-7", rssView);

                using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };
                using var createFeed = await http.PostAsJsonAsync(
                    $"{RssPrefix}/feeds",
                    new { uri = "https://example.test/rss-gate.xml", displayName = "Gated Feed Signal" },
                    Token
                );
                Assert.Equal(HttpStatusCode.OK, createFeed.StatusCode);

                var searchWhileActive = await http.GetFromJsonAsync<JsonElement>(
                    "/api/v1/workspace:query?query=Gated",
                    Token
                );
                var feedHit = Assert.Single(searchWhileActive.GetProperty("hits").EnumerateArray(), item =>
                    item.GetProperty("pluginId").GetString() == RssPluginId
                );
                Assert.StartsWith(
                    $"/plugins/{ArticlesPluginId}/reader/feeds/",
                    feedHit.GetProperty("targetPath").GetString(),
                    StringComparison.Ordinal
                );
                Assert.StartsWith(
                    "lazytuihub://local/tuihub.rss/feeds/",
                    feedHit.GetProperty("resourceUri").GetString(),
                    StringComparison.Ordinal
                );

                runtime.SetEnabled(ArticlesPluginId, false);
            }
            finally
            {
                await app.StopAsync(CancellationToken.None);
            }
        }

        await using var disabledApp = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
        ]);
        await disabledApp.StartAsync(Token);
        try
        {
            var runtime = disabledApp.Services.GetRequiredService<PluginRuntime>();
            Assert.False(runtime.IsActive(ArticlesPluginId));
            Assert.False(runtime.TryResolveResourceLink("lazytuihub://local/tuihub.rss/feeds/feed-7", out _, out _));

            using var http = new HttpClient { BaseAddress = new(disabledApp.Urls.Single()) };
            var searchWhileDisabled = await http.GetFromJsonAsync<JsonElement>(
                "/api/v1/workspace:query?query=Gated",
                Token
            );
            Assert.False(
                searchWhileDisabled.TryGetProperty("hits", out var hits)
                    && hits.EnumerateArray().Any(item => item.GetProperty("pluginId").GetString() == RssPluginId)
            );
        }
        finally
        {
            await disabledApp.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task GalleryAndAudioCalendarSyncPersistCompactResourceUris()
    {
        using var workspace = new PluginWorkspace();
        var galleryRoot = Path.Combine(workspace.DirectoryPath, "gallery-sync");
        var steamRoot = Path.Combine(galleryRoot, "userdata", "1", "760");
        var steamShots = Path.Combine(steamRoot, "remote", "555", "screenshots");
        Directory.CreateDirectory(steamShots);
        await File.WriteAllBytesAsync(
            Path.Combine(steamShots, "20261215120000_1.png"),
            GalleryPluginTests.CreateSolidPng(16, 16, 80, 120, 200),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(steamRoot, "screenshots.vdf"),
            """
            "screenshots"
            {
                "555"
                {
                    "0"
                    {
                        "filename" "555/screenshots/20261215120000_1.png"
                        "caption" "Synced Capture"
                        "creation" "1797336000"
                    }
                }
            }
            """,
            Token
        );

        var audioRoot = Path.Combine(workspace.DirectoryPath, "audio-sync");
        var workDir = Path.Combine(audioRoot, "Synced OST");
        Directory.CreateDirectory(workDir);
        await File.WriteAllBytesAsync(
            Path.Combine(workDir, "01 - Overture.wav"),
            AudioPluginTests.CreatePcmWav(2),
            Token
        );

        await using var app = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
        ]);
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };

            using var galleryScan = await http.PostAsJsonAsync(
                $"{GalleryPrefix}/origins:scanGalleryOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = galleryRoot,
                    label = "Sync Gallery",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, galleryScan.StatusCode);

            using var audioScan = await http.PostAsJsonAsync(
                $"{AudioPrefix}/origins:scanAudioOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = audioRoot,
                    label = "Sync Audio",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, audioScan.StatusCode);

            var works = await http.GetFromJsonAsync<JsonElement>($"{AudioPrefix}/works:query?scope=all", Token);
            var workId = Assert.Single(works.GetProperty("works").EnumerateArray()).GetProperty("id").GetString()!;
            var workDetail = (
                await http.GetFromJsonAsync<JsonElement>($"{AudioPrefix}/works/{workId}:inspectAudioWork", Token)
            ).GetProperty("detail");
            var track = Assert.Single(workDetail.GetProperty("tracks").EnumerateArray());
            var trackId = track.GetProperty("id").GetString()!;
            var variantKey = track.GetProperty("variantKey").GetString() ?? "";

            using var recordProgress = await http.PostAsJsonAsync(
                $"{AudioPrefix}/works/{workId}:recordAudioProgress",
                new
                {
                    trackId,
                    variantKey,
                    position = "2s",
                    completed = true,
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, recordProgress.StatusCode);

            var calendars = (await http.GetFromJsonAsync<JsonElement>($"{CalendarPrefix}/calendars", Token))
                .GetProperty("calendars")
                .EnumerateArray()
                .ToArray();

            var galleryCal = Assert.Single(calendars, cal =>
                cal.TryGetProperty("ownerPluginId", out var owner) && owner.GetString() == GalleryPluginId
            );
            var galleryEvents = await http.GetFromJsonAsync<JsonElement>(
                $"{CalendarPrefix}/{galleryCal.GetProperty("name").GetString()}/events",
                Token
            );
            var galleryEvent = Assert.Single(galleryEvents.GetProperty("calendarEvents").EnumerateArray());
            Assert.Equal("lazytuihub://local/tuihub.gallery/items", galleryEvent.GetProperty("uri").GetString());

            var audioCal = Assert.Single(calendars, cal =>
                cal.TryGetProperty("ownerPluginId", out var owner) && owner.GetString() == AudioPluginId
            );
            var audioEvents = await http.GetFromJsonAsync<JsonElement>(
                $"{CalendarPrefix}/{audioCal.GetProperty("name").GetString()}/events",
                Token
            );
            var audioEvent = Assert.Single(audioEvents.GetProperty("calendarEvents").EnumerateArray());
            Assert.Equal($"lazytuihub://local/tuihub.audio/works/{workId}", audioEvent.GetProperty("uri").GetString());
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    internal sealed class ForeignPagePlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            registration.Pages.Add(new("main", "Foreign", "apps", new(GamesPluginId, "games", AccessMode.Read)));
        }
    }

    internal sealed class ForeignBrowsePlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            registration.FilesystemBrowsePermissions.Add(new(GamesPluginId, "games", AccessMode.Write));
        }
    }

    internal sealed class ForeignNodePlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            registration.RegisterNodes = (nodes, _) =>
                nodes.RegisterOwned<string, string>(
                    new(
                        "tests.foreign.node",
                        "tests",
                        [PortDescriptor.Stream<string>(StreamNodes.Input)],
                        [PortDescriptor.Stream<string>(StreamNodes.Output)],
                        ExecutionTopology.PrimaryWorkspace,
                        new(GamesPluginId, "games", AccessMode.Write)
                    ),
                    (packet, _, _) => Task.FromResult(packet)
                );
        }
    }
}
