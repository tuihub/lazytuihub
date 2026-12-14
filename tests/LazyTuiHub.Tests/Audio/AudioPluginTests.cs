using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ATL;
using LazyTuiHub.Plugins;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class AudioPluginTests
{
    private const string AudioPluginId = "lazytuihub.plugin.tuihub.audio";
    private const string Prefix = "/api/plugins/lazytuihub.plugin.tuihub.audio/v1";
    private const string GalleryPrefix = "/api/plugins/lazytuihub.plugin.tuihub.gallery/v1";
    private const string MusicBrainzReleaseId = "11111111-2222-3333-4444-555555555555";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AudioScansNestedVariantsCueSheetsScriptsMovesAndStreamsWithHttpRange()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var workspace = new PluginWorkspace();
        var root = Path.Combine(workspace.DirectoryPath, "audio-samples");

        // 1. Voice work with nested WAV + WAV/No-SE variants + timed .lrc script.
        var voiceRoot = Path.Combine(root, "[NightCircle] [KSLA-0099] Whisper Session");
        var wavDir = Path.Combine(voiceRoot, "WAV");
        var noSeDir = Path.Combine(wavDir, "No-SE");
        Directory.CreateDirectory(wavDir);
        Directory.CreateDirectory(noSeDir);

        var wavBytes = CreatePcmWav(durationSeconds: 3);
        await File.WriteAllBytesAsync(Path.Combine(wavDir, "01_Opening.wav"), wavBytes, Token);
        await File.WriteAllBytesAsync(Path.Combine(noSeDir, "01_Opening.wav"), wavBytes, Token);
        await File.WriteAllTextAsync(
            Path.Combine(wavDir, "01_Opening.lrc"),
            "[00:00.50]Welcome back.\n[00:01.80]Close your eyes and relax.\n",
            Token
        );

        // 2. OST folder with Shift-JIS encoded .cue sheet slicing a single WAV image.
        var ostDir = Path.Combine(root, "Starlight OST");
        Directory.CreateDirectory(ostDir);
        await File.WriteAllBytesAsync(Path.Combine(ostDir, "disc1.wav"), CreatePcmWav(durationSeconds: 4), Token);
        var shiftJisCue = """
            PERFORMER "Starlight Ensemble"
            TITLE "Starlight Original Soundtrack"
            FILE "disc1.wav" WAVE
              TRACK 01 AUDIO
                TITLE "序章"
                INDEX 01 00:00:00
              TRACK 02 AUDIO
                TITLE "星海"
                INDEX 01 00:02:00
            """;
        await File.WriteAllBytesAsync(
            Path.Combine(ostDir, "disc1.cue"),
            Encoding.GetEncoding(932).GetBytes(shiftJisCue),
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

            using var scanResp = await http.PostAsJsonAsync(
                $"{Prefix}/origins:scanAudioOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = root,
                    label = "Audio Library",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);
            var scanBody = await scanResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(2, scanBody.GetProperty("worksAffected").GetInt32());
            Assert.Equal(4, scanBody.GetProperty("tracksIndexed").GetInt32());

            var works = (await http.GetFromJsonAsync<JsonElement>($"{Prefix}/works:query?scope=all", Token))
                .GetProperty("works")
                .EnumerateArray()
                .ToArray();
            Assert.Equal(2, works.Length);

            // Verify nested WAV + WAV/No-SE variants collapsed into one work.
            var voiceWork = works.Single(w => w.GetProperty("releaseCode").GetString() == "KSLA-0099");
            var voiceId = voiceWork.GetProperty("id").GetString()!;
            Assert.Equal("NightCircle", voiceWork.GetProperty("circle").GetString());
            Assert.True(voiceWork.GetProperty("hasScript").GetBoolean());
            Assert.True(voiceWork.GetProperty("hasLocal").GetBoolean());

            var voiceDetail = (
                await http.GetFromJsonAsync<JsonElement>($"{Prefix}/works/{voiceId}:inspectAudioWork", Token)
            ).GetProperty("detail");
            var variants = voiceDetail
                .GetProperty("variants")
                .EnumerateArray()
                .ToDictionary(v => v.GetProperty("key").GetString()!, v => v.GetProperty("label").GetString()!);
            Assert.Equal("WAV", variants["wav"]);
            Assert.Equal("WAV · No-SE", variants["wav-no-se"]);

            // Verify timed .lrc script parsing.
            var wavTrack = voiceDetail
                .GetProperty("tracks")
                .EnumerateArray()
                .First(t => t.GetProperty("variantKey").GetString() == "wav");
            var wavTrackId = wavTrack.GetProperty("id").GetString()!;
            var scriptAttId = wavTrack.GetProperty("scriptAttachmentId").GetString()!;
            Assert.False(string.IsNullOrWhiteSpace(scriptAttId));

            var script = await http.GetFromJsonAsync<JsonElement>(
                $"{Prefix}/attachments/{scriptAttId}:inspectAudioScript",
                Token
            );
            Assert.True(script.GetProperty("timed").GetBoolean());
            var cues = script.GetProperty("cues").EnumerateArray().ToArray();
            Assert.Equal(2, cues.Length);
            Assert.Equal("Welcome back.", cues[0].GetProperty("text").GetString());

            // Verify Shift-JIS CUE virtual track slicing.
            var ostWork = works.Single(w => w.GetProperty("id").GetString() != voiceId);
            var ostId = ostWork.GetProperty("id").GetString()!;
            var ostDetail = (
                await http.GetFromJsonAsync<JsonElement>($"{Prefix}/works/{ostId}:inspectAudioWork", Token)
            ).GetProperty("detail");
            var ostTracks = ostDetail.GetProperty("tracks").EnumerateArray().ToArray();
            Assert.Equal(2, ostTracks.Length);
            Assert.All(ostTracks, tr => Assert.True(tr.GetProperty("isCueVirtual").GetBoolean()));
            Assert.Equal("序章", ostTracks[0].GetProperty("title").GetString());
            Assert.Equal("星海", ostTracks[1].GetProperty("title").GetString());
            Assert.Equal("2s", ostTracks[1].GetProperty("clipStart").GetString());

            // Verify HTTP 206 Partial Content Range streaming.
            var streamUri = wavTrack.GetProperty("streamUri").GetString()!;
            using var rangeReq = new HttpRequestMessage(HttpMethod.Get, streamUri);
            rangeReq.Headers.Range = new RangeHeaderValue(0, 1023);
            using var rangeResp = await http.SendAsync(rangeReq, Token);
            Assert.Equal(HttpStatusCode.PartialContent, rangeResp.StatusCode);
            Assert.Equal("audio/wav", rangeResp.Content.Headers.ContentType?.MediaType);
            var chunk = await rangeResp.Content.ReadAsByteArrayAsync(Token);
            Assert.Equal(1024, chunk.Length);

            // Verify resume progress, playlist creation, and folder-move fingerprint reconciliation.
            using var progResp = await http.PostAsJsonAsync(
                $"{Prefix}/works/{voiceId}:recordAudioProgress",
                new
                {
                    trackId = wavTrackId,
                    variantKey = "wav",
                    position = "1.500s",
                    completed = false,
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, progResp.StatusCode);

            using var plResp = await http.PostAsJsonAsync(
                $"{Prefix}/playlists:saveAudioPlaylist",
                new
                {
                    displayName = "Night Chill",
                    description = "Sleep",
                    trackIds = new[] { wavTrackId },
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, plResp.StatusCode);
            var plId = (await plResp.Content.ReadFromJsonAsync<JsonElement>(Token))
                .GetProperty("playlist")
                .GetProperty("id")
                .GetString()!;

            // Move the work directory on disk and rescan -> work ID, resume progress, and playlist track IDs survive!
            var movedParent = Path.Combine(root, "moved");
            Directory.CreateDirectory(movedParent);
            Directory.Move(voiceRoot, Path.Combine(movedParent, Path.GetFileName(voiceRoot)));

            using var rescanResp = await http.PostAsJsonAsync(
                $"{Prefix}/origins:scanAudioOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = root,
                    label = "Audio Library",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, rescanResp.StatusCode);

            var continueWorks = (
                await http.GetFromJsonAsync<JsonElement>($"{Prefix}/works:query?scope=continue", Token)
            )
                .GetProperty("works")
                .EnumerateArray()
                .ToArray();
            var resumed = Assert.Single(continueWorks);
            Assert.Equal(voiceId, resumed.GetProperty("id").GetString());

            var afterMoveDetail = (
                await http.GetFromJsonAsync<JsonElement>($"{Prefix}/works/{voiceId}:inspectAudioWork", Token)
            ).GetProperty("detail");
            Assert.Contains(afterMoveDetail.GetProperty("tracks").EnumerateArray(), t =>
                t.GetProperty("id").GetString() == wavTrackId
            );

            var playlistWorks = (
                await http.GetFromJsonAsync<JsonElement>($"{Prefix}/works:query?scope=all&playlist_id={plId}", Token)
            )
                .GetProperty("works")
                .EnumerateArray()
                .ToArray();
            Assert.Equal(voiceId, Assert.Single(playlistWorks).GetProperty("id").GetString());

            var search = await http.GetFromJsonAsync<JsonElement>("/api/v1/workspace:query?query=KSLA-0099", Token);
            var hit = Assert.Single(search.GetProperty("hits").EnumerateArray());
            Assert.Equal(
                $"/plugins/{AudioPluginId}/audio/all?work={voiceId}",
                hit.GetProperty("targetPath").GetString()
            );

            using var rmPlResp = await http.PostAsJsonAsync(
                $"{Prefix}/playlists/{plId}:removeAudioPlaylist",
                new { },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, rmPlResp.StatusCode);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task BangumiAudioCatalogQueriesOfflineMusicSubjectsAndLinksWork()
    {
        using var workspace = new PluginWorkspace();
        var catalogPath = Path.Combine(workspace.DirectoryPath, "test-bangumi.sqlite");
        CreateTestBangumiDatabase(catalogPath);

        var root = Path.Combine(workspace.DirectoryPath, "ost-sample");
        var albumDir = Path.Combine(root, "Moonlight OST");
        Directory.CreateDirectory(albumDir);
        await File.WriteAllBytesAsync(Path.Combine(albumDir, "01_Theme.wav"), CreatePcmWav(durationSeconds: 1), Token);

        await using var app = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
            $"--Audio:bangumi:Database={catalogPath}",
        ]);
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };
            using var scanResp = await http.PostAsJsonAsync(
                $"{Prefix}/origins:scanAudioOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = root,
                    label = "OSTs",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);

            var workId = (await http.GetFromJsonAsync<JsonElement>($"{Prefix}/works:query?scope=all", Token))
                .GetProperty("works")[0]
                .GetProperty("id")
                .GetString()!;

            var search = await http.GetFromJsonAsync<JsonElement>(
                $"{Prefix}/audioCatalog:search?provider_id=bangumi&query=Moonlight",
                Token
            );
            var candidate = Assert.Single(search.GetProperty("candidates").EnumerateArray());
            Assert.Equal("3001", candidate.GetProperty("externalId").GetString());
            Assert.Equal("Moonlight Original Soundtrack", candidate.GetProperty("title").GetString());

            using var linkResp = await http.PostAsJsonAsync(
                $"{Prefix}/works/{workId}:linkAudioCatalog",
                new { providerId = "bangumi", externalId = "3001" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, linkResp.StatusCode);
            var linked = (await linkResp.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("detail");
            Assert.Equal("月光原声集", linked.GetProperty("summary").GetProperty("altTitle").GetString());
            Assert.Equal("2025-11-20", linked.GetProperty("summary").GetProperty("released").GetString());
            Assert.Single(linked.GetProperty("catalogLinks").EnumerateArray());

            using var unlinkResp = await http.PostAsJsonAsync(
                $"{Prefix}/works/{workId}:unlinkAudioCatalog",
                new { providerId = "bangumi", externalId = "3001" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, unlinkResp.StatusCode);
            var unlinked = (await unlinkResp.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("detail");
            Assert.False(unlinked.TryGetProperty("catalogLinks", out var links) && links.GetArrayLength() > 0);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task OfficialExtensionsSupportMusicBrainzBangumiAccountSteamGogAndGamesDisabledIndependence()
    {
        using var workspace = new PluginWorkspace();
        var catalogPath = Path.Combine(workspace.DirectoryPath, "bgm-ext.sqlite");
        CreateTestBangumiDatabase(catalogPath);

        var root = Path.Combine(workspace.DirectoryPath, "ext-audio");
        var mbDir = Path.Combine(root, "Tagged Album");
        var steamappsDir = Path.Combine(root, "steamapps");
        var steamMusicDir = Path.Combine(steamappsDir, "music", "Celestial Soundtrack");
        var gogGameDir = Path.Combine(root, "Chronos");
        var gogOstDir = Path.Combine(gogGameDir, "OST");

        Directory.CreateDirectory(mbDir);
        Directory.CreateDirectory(steamMusicDir);
        Directory.CreateDirectory(gogOstDir);

        var taggedWavPath = Path.Combine(mbDir, "01_Overture.wav");
        await File.WriteAllBytesAsync(taggedWavPath, CreatePcmWav(durationSeconds: 1), Token);
        var atlTrack = new Track(taggedWavPath) { CatalogNumber = "KSLA-0001" };
        atlTrack.Save(ATL.AudioData.MetaDataIOFactory.TagType.ID3V2);

        await File.WriteAllBytesAsync(
            Path.Combine(steamMusicDir, "01_Main.wav"),
            CreatePcmWav(durationSeconds: 1),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(steamappsDir, "appmanifest_99001.acf"),
            """
            "AppState"
            {
                "appid" "99001"
                "name" "Celestial Original Soundtrack"
                "installdir" "Celestial Soundtrack"
            }
            """,
            Token
        );

        await File.WriteAllTextAsync(
            Path.Combine(gogGameDir, "goggame-1207658930.info"),
            """
            {
                "gameId": "1207658930",
                "rootGameId": "1207658930",
                "name": "Chronos"
            }
            """,
            Token
        );
        await File.WriteAllBytesAsync(Path.Combine(gogOstDir, "01_Dawn.wav"), CreatePcmWav(durationSeconds: 1), Token);

        await using var stub = await StartAudioExtensionsStubAsync();
        var stubUrl = stub.Urls.Single();

        await using (
            var app = ApplicationHost.Create([
                "--urls=http://127.0.0.1:0",
                $"--database={workspace.Database}",
                $"--plugin-directory={workspace.Plugins}",
                $"--Audio:musicbrainz:Endpoint={stubUrl}",
                $"--Audio:bangumi:ApiEndpoint={stubUrl}/v0",
                $"--Audio:bangumi:Database={catalogPath}",
            ])
        )
        {
            await app.StartAsync(Token);
            try
            {
                using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };

                using var scanResp = await http.PostAsJsonAsync(
                    $"{Prefix}/origins:scanAudioOrigin",
                    new
                    {
                        scanner = "discover",
                        rootPath = root,
                        label = "Extensions Scan",
                    },
                    Token
                );
                Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);

                var works = (await http.GetFromJsonAsync<JsonElement>($"{Prefix}/works:query?scope=all", Token))
                    .GetProperty("works")
                    .EnumerateArray()
                    .ToArray();
                Assert.Equal(3, works.Length);

                var steamWork = works.Single(w =>
                    w.GetProperty("title").GetString() == "Celestial Original Soundtrack"
                );
                Assert.Equal("Soundtrack", steamWork.GetProperty("category").GetString());

                var gogWork = works.Single(w => w.GetProperty("gameTitle").GetString() == "Chronos");
                Assert.Equal("Soundtrack", gogWork.GetProperty("category").GetString());

                var taggedWork = works.Single(w => w.GetProperty("releaseCode").GetString() == "KSLA-0001");
                var taggedWorkId = taggedWork.GetProperty("id").GetString()!;

                // Auto-Fill matches MusicBrainz via catno:KSLA-0001.
                using var fillResp = await http.PostAsJsonAsync(
                    $"{Prefix}/works/{taggedWorkId}:fillAudioWork",
                    new { },
                    Token
                );
                Assert.Equal(HttpStatusCode.OK, fillResp.StatusCode);
                var fillBody = await fillResp.Content.ReadFromJsonAsync<JsonElement>(Token);
                Assert.Equal(1, fillBody.GetProperty("linkedCount").GetInt32());
                var filledDetail = fillBody.GetProperty("detail");
                var filledSummary = filledDetail.GetProperty("summary");
                Assert.False(filledSummary.TryGetProperty("needsMatch", out var nm) && nm.GetBoolean());
                Assert.Equal("Key Sounds Label", filledSummary.GetProperty("circle").GetString());

                // Connect MusicBrainz and Bangumi online accounts.
                using var mbConnectResp = await http.PostAsJsonAsync(
                    $"{Prefix}/connections:connectAudioAccount",
                    new { providerId = "musicbrainz", secret = "mb-oauth-token" },
                    Token
                );
                Assert.Equal(HttpStatusCode.OK, mbConnectResp.StatusCode);
                Assert.Equal(
                    1,
                    (await mbConnectResp.Content.ReadFromJsonAsync<JsonElement>(Token))
                        .GetProperty("syncedCount")
                        .GetInt32()
                );

                using var bgmConnectResp = await http.PostAsJsonAsync(
                    $"{Prefix}/connections:connectAudioAccount",
                    new { providerId = "bangumi", secret = "bgm-pat-token" },
                    Token
                );
                Assert.Equal(HttpStatusCode.OK, bgmConnectResp.StatusCode);
                Assert.Equal(
                    1,
                    (await bgmConnectResp.Content.ReadFromJsonAsync<JsonElement>(Token))
                        .GetProperty("syncedCount")
                        .GetInt32()
                );

                var onlineWorks = (
                    await http.GetFromJsonAsync<JsonElement>($"{Prefix}/works:query?scope=online", Token)
                )
                    .GetProperty("works")
                    .EnumerateArray()
                    .ToArray();
                Assert.Equal(2, onlineWorks.Length);

                // Disable Games to prove multi-domain CompatibleWith extensions keep running independently.
                app.Services.GetRequiredService<PluginRuntime>().SetEnabled("lazytuihub.plugin.tuihub.games", false);
            }
            finally
            {
                await app.StopAsync(CancellationToken.None);
            }
        }

        // Restart host with Games disabled -> Steam, GOG, Bangumi, Danbooru, MusicBrainz stay active!
        await using var withoutGames = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
            $"--Audio:musicbrainz:Endpoint={stubUrl}",
            $"--Audio:bangumi:ApiEndpoint={stubUrl}/v0",
            $"--Audio:bangumi:Database={catalogPath}",
        ]);
        await withoutGames.StartAsync(Token);
        try
        {
            var states = withoutGames
                .Services.GetRequiredService<PluginRuntime>()
                .List()
                .ToDictionary(p => p.Saved.Spec.Id, p => p.Activation, StringComparer.Ordinal);

            Assert.Equal("disabled", states["lazytuihub.plugin.tuihub.games"]);
            Assert.Equal("active", states["lazytuihub.plugin.tuihub.steam"]);
            Assert.Equal("active", states["lazytuihub.plugin.tuihub.gog"]);
            Assert.Equal("active", states["lazytuihub.plugin.tuihub.bangumi"]);
            Assert.Equal("active", states["lazytuihub.plugin.tuihub.danbooru"]);
            Assert.Equal("active", states["lazytuihub.plugin.tuihub.musicbrainz"]);
            Assert.Equal("active", states["lazytuihub.plugin.tuihub.gallery"]);
            Assert.Equal("active", states["lazytuihub.plugin.tuihub.audio"]);

            using var http = new HttpClient { BaseAddress = new(withoutGames.Urls.Single()) };
            var audioOverview = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/audio:inspect", Token);
            var audioCatalogIds = audioOverview
                .GetProperty("catalogs")
                .EnumerateArray()
                .Select(c => c.GetProperty("providerId").GetString())
                .ToArray();
            Assert.Contains("bangumi", audioCatalogIds);
            Assert.Contains("musicbrainz", audioCatalogIds);
            Assert.Contains("steam", audioCatalogIds);

            var galleryOverview = await http.GetFromJsonAsync<JsonElement>($"{GalleryPrefix}/gallery:inspect", Token);
            Assert.Contains(galleryOverview.GetProperty("scanners").EnumerateArray(), s =>
                s.GetProperty("id").GetString() == "steam-screenshots"
            );
            Assert.Contains(galleryOverview.GetProperty("catalogs").EnumerateArray(), c =>
                c.GetProperty("id").GetString() == "danbooru"
            );
        }
        finally
        {
            await withoutGames.StopAsync(CancellationToken.None);
            await stub.StopAsync(CancellationToken.None);
        }
    }

    private static async Task<WebApplication> StartAudioExtensionsStubAsync()
    {
        var mbRelease = new Dictionary<string, object?>
        {
            ["id"] = MusicBrainzReleaseId,
            ["title"] = "Air Original Soundtrack",
            ["date"] = "2002-09-27",
            ["disambiguation"] = "First press",
            ["artist-credit"] = new[] { new { name = "Shinji Orito", joinphrase = "" } },
            ["label-info"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["catalog-number"] = "KSLA-0001",
                    ["label"] = new { name = "Key Sounds Label" },
                },
            },
            ["release-group"] = new Dictionary<string, object?> { ["secondary-types"] = new[] { "Soundtrack" } },
            ["genres"] = new[] { new { name = "soundtrack" } },
        };

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var stub = builder.Build();

        stub.MapGet("/ws/2/release", (string? query) =>
        {
            if (query is not null && query.Contains("KSLA-0001", StringComparison.OrdinalIgnoreCase))
                return Results.Json(new { releases = new[] { mbRelease } });
            return Results.Json(new { releases = Array.Empty<object>() });
        });
        stub.MapGet($"/ws/2/release/{MusicBrainzReleaseId}", () => Results.Json(mbRelease));
        stub.MapGet("/ws/2/collection", (HttpContext ctx) =>
        {
            if (!string.Equals(ctx.Request.Headers.Authorization, "Bearer mb-oauth-token", StringComparison.Ordinal))
                return Results.Unauthorized();
            return Results.Json(
                new
                {
                    collections = new[]
                    {
                        new Dictionary<string, object?>
                        {
                            ["id"] = "col-1",
                            ["name"] = "Favorite OSTs",
                            ["editor"] = "alice_mb",
                            ["entity-type"] = "release",
                        },
                    },
                }
            );
        });
        stub.MapGet("/ws/2/collection/col-1/releases", (HttpContext ctx) =>
        {
            if (!string.Equals(ctx.Request.Headers.Authorization, "Bearer mb-oauth-token", StringComparison.Ordinal))
                return Results.Unauthorized();
            return Results.Json(new { releases = new[] { mbRelease } });
        });

        stub.MapGet("/v0/me", (HttpContext ctx) =>
        {
            if (!string.Equals(ctx.Request.Headers.Authorization, "Bearer bgm-pat-token", StringComparison.Ordinal))
                return Results.Unauthorized();
            return Results.Json(
                new
                {
                    id = 88,
                    username = "bgm_user",
                    nickname = "BgmListener",
                }
            );
        });
        stub.MapGet("/v0/users/bgm_user/collections", (HttpContext ctx) =>
        {
            if (!string.Equals(ctx.Request.Headers.Authorization, "Bearer bgm-pat-token", StringComparison.Ordinal))
                return Results.Unauthorized();
            return Results.Json(
                new
                {
                    total = 1,
                    data = new[]
                    {
                        new
                        {
                            subject_id = 3001,
                            type = 2,
                            tags = new[] { "ost", "piano" },
                            subject = new
                            {
                                name = "Moonlight Original Soundtrack",
                                name_cn = "月光原声集",
                                date = "2025-11-20",
                            },
                        },
                    },
                }
            );
        });

        await stub.StartAsync(Token);
        return stub;
    }

    private static void CreateTestBangumiDatabase(string path)
    {
        using var conn = new SqliteConnection($"Data Source={path};Pooling=False");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE subject (
                id INTEGER PRIMARY KEY,
                type INTEGER NOT NULL,
                name TEXT NOT NULL,
                name_cn TEXT,
                summary TEXT,
                date TEXT
            );
            INSERT INTO subject VALUES (3001, 3, 'Moonlight Original Soundtrack', '月光原声集', 'Complete score.', '2025-11-20');
            INSERT INTO subject VALUES (4001, 4, 'Moonlight Game', '月光游戏', 'Not a music subject.', '2025-11-10');
            """;
        cmd.ExecuteNonQuery();
    }

    internal static byte[] CreatePcmWav(int durationSeconds)
    {
        const int sampleRate = 8000;
        const short channels = 1;
        const short bitsPerSample = 16;
        var sampleCount = sampleRate * durationSeconds;
        var dataSize = sampleCount * channels * (bitsPerSample / 8);
        var buffer = new byte[44 + dataSize];

        Encoding.ASCII.GetBytes("RIFF").CopyTo(buffer, 0);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(4, 4), 36 + dataSize);
        Encoding.ASCII.GetBytes("WAVE").CopyTo(buffer, 8);
        Encoding.ASCII.GetBytes("fmt ").CopyTo(buffer, 12);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(16, 4), 16);
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(20, 2), 1); // PCM
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(22, 2), channels);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(24, 4), sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(28, 4), sampleRate * channels * (bitsPerSample / 8));
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(32, 2), (short)(channels * (bitsPerSample / 8)));
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(34, 2), bitsPerSample);
        Encoding.ASCII.GetBytes("data").CopyTo(buffer, 36);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(40, 4), dataSize);

        for (var i = 0; i < sampleCount; i++)
        {
            var sample = (short)(Math.Sin(2.0 * Math.PI * 440.0 * i / sampleRate) * 4000);
            BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(44 + i * 2, 2), sample);
        }
        return buffer;
    }
}
