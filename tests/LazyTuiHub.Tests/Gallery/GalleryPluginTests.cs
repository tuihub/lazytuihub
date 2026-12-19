using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using SkiaSharp;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class GalleryPluginTests
{
    private const string GalleryPluginId = "lazytuihub.plugin.tuihub.gallery";
    private const string Prefix = "/api/plugins/lazytuihub.plugin.tuihub.gallery/v1";
    private const string AdminUser = "admin";
    private const string ReaderUser = "alice";
    private const string SpaceHeader = "X-LazyTuiHub-Space";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GalleryScansMultiPageArtworksSteamScreenshotsDeduplicatesMovesAndSupportsCuration()
    {
        using var workspace = new PluginWorkspace();
        var root = Path.Combine(workspace.DirectoryPath, "gallery-samples");
        var artworksDir = Path.Combine(root, "artworks");
        var steamRoot = Path.Combine(root, "userdata", "123", "760");
        var steamShots = Path.Combine(steamRoot, "remote", "324160", "screenshots");
        Directory.CreateDirectory(artworksDir);
        Directory.CreateDirectory(steamShots);

        var page0Path = Path.Combine(artworksDir, "99887766_p0.png");
        var page1Path = Path.Combine(artworksDir, "99887766_p1.png");
        var skylinePath = Path.Combine(artworksDir, "skyline.png");
        var extraPath = Path.Combine(artworksDir, "portrait.png");
        var steamShotPath = Path.Combine(steamShots, "20261213210000_1.png");

        await File.WriteAllBytesAsync(page0Path, CreateSolidPng(32, 20, 40, 110, 210), Token);
        await File.WriteAllBytesAsync(page1Path, CreateSolidPng(32, 20, 90, 140, 220), Token);
        await File.WriteAllBytesAsync(skylinePath, CreateSolidPng(48, 20, 200, 90, 60), Token);
        await File.WriteAllBytesAsync(extraPath, CreateSolidPng(16, 30, 60, 180, 120), Token);
        await File.WriteAllBytesAsync(steamShotPath, CreateSolidPng(40, 22, 30, 50, 90), Token);

        var vdf = """
            "screenshots"
            {
                "324160"
                {
                    "0"
                    {
                        "filename" "324160/screenshots/20261213210000_1.png"
                        "caption" "Boss Victory"
                        "creation" "1797195600"
                    }
                }
            }
            """;
        await File.WriteAllTextAsync(Path.Combine(steamRoot, "screenshots.vdf"), vdf, Token);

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
                $"{Prefix}/origins:scanGalleryOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = root,
                    label = "Sample Gallery",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);
            var scanBody = await scanResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(5, scanBody.GetProperty("scannedFiles").GetInt32());
            Assert.Equal(4, scanBody.GetProperty("itemsAffected").GetInt32());

            var overview = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/gallery:inspect", Token);
            var counts = overview.GetProperty("scopeCounts");
            Assert.Equal(4, counts.GetProperty("all").GetInt32());
            Assert.Equal(4, counts.GetProperty("local").GetInt32());
            Assert.Equal(1, counts.GetProperty("sets").GetInt32());
            Assert.Equal(4, counts.GetProperty("needsMatch").GetInt32());
            var categories = overview.GetProperty("categories").EnumerateArray().Select(c => c.GetString()).ToArray();
            Assert.Contains("Screenshot", categories);

            var querySets = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/items:query?scope=sets", Token);
            var multiPage = Assert.Single(querySets.GetProperty("items").EnumerateArray());
            Assert.Equal(2, multiPage.GetProperty("pageCount").GetInt32());
            Assert.Equal("99887766", multiPage.GetProperty("title").GetString());

            var queryShots = await http.GetFromJsonAsync<JsonElement>(
                $"{Prefix}/items:query?scope=all&category=Screenshot",
                Token
            );
            var shot = Assert.Single(queryShots.GetProperty("items").EnumerateArray());
            Assert.Equal("steam:324160", shot.GetProperty("externalHint").GetString());
            Assert.Equal("Screenshot", shot.GetProperty("category").GetString());
            Assert.Equal("Boss Victory", shot.GetProperty("title").GetString());
            Assert.True(shot.TryGetProperty("captureTime", out _));

            // Thumbnail and original HTTP delivery.
            var thumbUri = shot.GetProperty("thumbnailUri").GetString()!;
            var origUri = shot.GetProperty("originalUri").GetString()!;
            using var thumbResp = await http.GetAsync(thumbUri, Token);
            Assert.Equal(HttpStatusCode.OK, thumbResp.StatusCode);
            Assert.Equal("image/jpeg", thumbResp.Content.Headers.ContentType?.MediaType);
            Assert.NotNull(thumbResp.Headers.ETag);

            using var origResp = await http.GetAsync(origUri, Token);
            Assert.Equal(HttpStatusCode.OK, origResp.StatusCode);
            Assert.Equal("image/png", origResp.Content.Headers.ContentType?.MediaType);

            // Edit skyline item, move file on disk, rescan -> SHA-256 preserves metadata.
            var allItems = (await http.GetFromJsonAsync<JsonElement>($"{Prefix}/items:query?scope=all", Token))
                .GetProperty("items")
                .EnumerateArray()
                .ToArray();
            var skyline = allItems.Single(i => i.GetProperty("title").GetString() == "skyline");
            var skylineId = skyline.GetProperty("id").GetString()!;
            var portrait = allItems.Single(i => i.GetProperty("title").GetString() == "portrait");
            var portraitId = portrait.GetProperty("id").GetString()!;

            using var editResp = await http.PostAsJsonAsync(
                $"{Prefix}/items/{skylineId}:editGalleryItem",
                new
                {
                    title = "Neon Skyline",
                    creator = "Mika",
                    updateTags = true,
                    tags = new[] { "cg", "night" },
                    updateFavorite = true,
                    favorite = true,
                    updateRating = true,
                    rating = 5,
                    updateNotes = true,
                    notes = "Hero backdrop",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);

            var movedDir = Path.Combine(artworksDir, "archive");
            Directory.CreateDirectory(movedDir);
            File.Move(skylinePath, Path.Combine(movedDir, "skyline_moved.png"));

            using var rescanResp = await http.PostAsJsonAsync(
                $"{Prefix}/origins:scanGalleryOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = root,
                    label = "Sample Gallery",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, rescanResp.StatusCode);

            var afterMove = (
                await http.GetFromJsonAsync<JsonElement>($"{Prefix}/items/{skylineId}:inspectGalleryItem", Token)
            ).GetProperty("detail");
            Assert.Equal("Neon Skyline", afterMove.GetProperty("summary").GetProperty("title").GetString());
            Assert.Equal("Mika", afterMove.GetProperty("summary").GetProperty("creator").GetString());
            Assert.True(afterMove.GetProperty("summary").GetProperty("favorite").GetBoolean());
            Assert.Equal(5, afterMove.GetProperty("summary").GetProperty("rating").GetInt32());

            // Workspace global search deep-link.
            var search = await http.GetFromJsonAsync<JsonElement>("/api/v1/workspace:query?query=Mika", Token);
            var hit = Assert.Single(search.GetProperty("hits").EnumerateArray());
            Assert.Equal(
                $"/plugins/{GalleryPluginId}/gallery/all?item={skylineId}",
                hit.GetProperty("targetPath").GetString()
            );

            // Group two items into a set, then split back.
            using var groupResp = await http.PostAsJsonAsync(
                $"{Prefix}/items:group",
                new { itemIds = new[] { skylineId, portraitId }, title = "Combined Set" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, groupResp.StatusCode);
            var grouped = (await groupResp.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("detail");
            Assert.Equal(2, grouped.GetProperty("pages").GetArrayLength());
            Assert.Equal("Combined Set", grouped.GetProperty("summary").GetProperty("title").GetString());

            using var splitResp = await http.PostAsJsonAsync(
                $"{Prefix}/items/{skylineId}:splitGalleryItem",
                new { },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, splitResp.StatusCode);
            var splitBody = await splitResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(2, splitBody.GetProperty("items").GetArrayLength());
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task SignedMediaTicketsEnforceAccessControlAndImmediateRevocation()
    {
        using var workspace = new PluginWorkspace();
        var samples = Path.Combine(workspace.DirectoryPath, "secured-art");
        Directory.CreateDirectory(samples);
        await File.WriteAllBytesAsync(
            Path.Combine(samples, "secret_art.png"),
            CreateSolidPng(24, 24, 150, 40, 180),
            Token
        );

        using var certificate = TestTls.CreateLocalCertificate();
        var certFile = Path.Combine(workspace.DirectoryPath, "gallery-access.pfx");
        var password = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(certFile, certificate.Export(X509ContentType.Pkcs12, password), Token);

        await using var app = ApplicationHost.Create([
            "--Access:Enabled=true",
            $"--Access:AdminUser={AdminUser}",
            $"--Access:AdminPassword={password}",
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
            "--Kestrel:Endpoints:Main:Url=https://127.0.0.1:0",
            $"--Kestrel:Endpoints:Main:Certificate:Path={certFile}",
            $"--Kestrel:Endpoints:Main:Certificate:Password={password}",
        ]);
        await app.StartAsync(Token);
        try
        {
            var endpoint = new Uri(app.Urls.Single());
            using var adminHttp = TestTls.CreateClient(endpoint, certificate);
            var adminAccount = await SignInAsync(adminHttp, AdminUser, password);

            using var addUser = await adminHttp.PostAsJsonAsync(
                "/api/v1/access:addAccessUser",
                new { username = ReaderUser, password },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addUser.StatusCode);

            using var scanResp = await adminHttp.PostAsJsonAsync(
                $"{Prefix}/origins:scanGalleryOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = samples,
                    label = "Private",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);

            var galleryUri = LazyTuiHub.Framework.ResourceUri.InSpace(GalleryPluginId, adminAccount, "items");
            using var grantResp = await adminHttp.PostAsJsonAsync(
                "/api/v1/access:configureAccessGrant",
                new
                {
                    username = ReaderUser,
                    uri = galleryUri,
                    mode = "read",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, grantResp.StatusCode);

            using var aliceHttp = TestTls.CreateClient(endpoint, certificate);
            _ = await SignInAsync(aliceHttp, ReaderUser, password);
            aliceHttp.DefaultRequestHeaders.Add(SpaceHeader, adminAccount);

            var queried = await aliceHttp.GetFromJsonAsync<JsonElement>($"{Prefix}/items:query?scope=all", Token);
            var item = Assert.Single(queried.GetProperty("items").EnumerateArray());
            var signedThumbUri = item.GetProperty("thumbnailUri").GetString()!;
            Assert.Contains("?ticket=", signedThumbUri, StringComparison.Ordinal);

            var unsignedPath = signedThumbUri[..signedThumbUri.IndexOf('?', StringComparison.Ordinal)];
            var ticketQuery = signedThumbUri[signedThumbUri.IndexOf('?', StringComparison.Ordinal)..];
            var mismatchedPath =
                unsignedPath.Replace("/thumbnails/", "/originals/", StringComparison.Ordinal) + ticketQuery;

            // Bare browser-like client (no Authorization Bearer header).
            using var bareHttp = TestTls.CreateClient(endpoint, certificate);

            using var unauthResp = await bareHttp.GetAsync(unsignedPath, Token);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

            using var ticketResp = await bareHttp.GetAsync(signedThumbUri, Token);
            Assert.Equal(HttpStatusCode.OK, ticketResp.StatusCode);
            Assert.Equal("image/jpeg", ticketResp.Content.Headers.ContentType?.MediaType);
            Assert.Contains(
                "no-store",
                ticketResp.Headers.CacheControl?.ToString() ?? string.Empty,
                StringComparison.OrdinalIgnoreCase
            );

            using var headReq = new HttpRequestMessage(HttpMethod.Head, signedThumbUri);
            using var headResp = await bareHttp.SendAsync(headReq, Token);
            Assert.Equal(HttpStatusCode.OK, headResp.StatusCode);

            using var mismatchResp = await bareHttp.GetAsync(mismatchedPath, Token);
            Assert.Equal(HttpStatusCode.Forbidden, mismatchResp.StatusCode);

            // Revoke Alice's grant -> outstanding ticket fails immediately with 403.
            using var revokeResp = await adminHttp.PostAsJsonAsync(
                "/api/v1/access:configureAccessGrant",
                new
                {
                    username = ReaderUser,
                    uri = galleryUri,
                    mode = "none",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, revokeResp.StatusCode);

            using var afterRevokeResp = await bareHttp.GetAsync(signedThumbUri, Token);
            Assert.Equal(HttpStatusCode.Forbidden, afterRevokeResp.StatusCode);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task SpatialColorSearchHandlesWebpAlphaLineArtCompositionAndSamePageFilters()
    {
        using var workspace = new PluginWorkspace();
        var root = Path.Combine(workspace.DirectoryPath, "color-samples");
        Directory.CreateDirectory(root);

        var darkGray = new SKColor(0x52, 0x52, 0x5B, 0xFF);
        var lightGray = new SKColor(0xA1, 0xA1, 0xAA, 0xFF);
        var pureBlack = new SKColor(0x14, 0x14, 0x14, 0xFF);
        var pureWhite = new SKColor(0xFA, 0xFA, 0xFA, 0xFF);
        var orange = new SKColor(0xF5, 0x7C, 0x00, 0xFF);
        var skyBlue = new SKColor(0x29, 0xB6, 0xF6, 0xFF);
        var yellow = new SKColor(0xFD, 0xD8, 0x35, 0xFF);
        var pink = new SKColor(0xF4, 0x8F, 0xB1, 0xFF);
        var crimson = new SKColor(0x8E, 0x24, 0x30, 0xFF);
        var cyan = new SKColor(0x00, 0xAC, 0xC1, 0xFF);
        var transparent = new SKColor(0x00, 0x00, 0x00, 0x00);

        await File.WriteAllBytesAsync(
            Path.Combine(root, "sunset_corner.webp"),
            CreateImage(160, 100, SKEncodedImageFormat.Webp, (x, y) => x >= 128 && y < 20 ? orange : darkGray),
            Token
        );
        await File.WriteAllBytesAsync(
            Path.Combine(root, "near_orange.webp"),
            CreateImage(160, 100, SKEncodedImageFormat.Webp, (x, y) =>
                x >= 96 && x < 128 && y < 20 ? orange : darkGray
            ),
            Token
        );
        await File.WriteAllBytesAsync(
            Path.Combine(root, "pure_white.png"),
            CreateImage(100, 100, SKEncodedImageFormat.Png, (_, _) => pureWhite),
            Token
        );
        await File.WriteAllBytesAsync(
            Path.Combine(root, "pure_black.png"),
            CreateImage(100, 100, SKEncodedImageFormat.Png, (_, _) => pureBlack),
            Token
        );
        await File.WriteAllBytesAsync(
            Path.Combine(root, "sky_and_sun.png"),
            CreateImage(100, 100, SKEncodedImageFormat.Png, (_, y) => y < 50 ? skyBlue : yellow),
            Token
        );
        await File.WriteAllBytesAsync(
            Path.Combine(root, "solid_sky.png"),
            CreateImage(100, 100, SKEncodedImageFormat.Png, (_, _) => skyBlue),
            Token
        );
        await File.WriteAllBytesAsync(
            Path.Combine(root, "lineart_gold.png"),
            CreateImage(100, 100, SKEncodedImageFormat.Png, (x, y) =>
                x >= 40 && x < 60 && y >= 40 && y < 60 ? ((y & 1) == 0 ? pureBlack : yellow) : lightGray
            ),
            Token
        );
        await File.WriteAllBytesAsync(
            Path.Combine(root, "transparent_sprite.webp"),
            CreateImage(100, 100, SKEncodedImageFormat.Webp, (x, y) =>
                x >= 40 && x < 60 && y >= 40 && y < 60 ? pink : transparent
            ),
            Token
        );
        await File.WriteAllBytesAsync(
            Path.Combine(root, "comic_p0.png"),
            CreateImage(160, 100, SKEncodedImageFormat.Png, (_, _) => crimson),
            Token
        );
        await File.WriteAllBytesAsync(
            Path.Combine(root, "comic_p1.png"),
            CreateImage(100, 160, SKEncodedImageFormat.Png, (_, _) => cyan),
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
                $"{Prefix}/origins:scanGalleryOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = root,
                    label = "Color Lab",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);
            var scanBody = await scanResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(10, scanBody.GetProperty("scannedFiles").GetInt32());
            Assert.Equal(9, scanBody.GetProperty("itemsAffected").GetInt32());

            // 1. WebP assets produce real cached JPEG thumbnails.
            var allItems = (await http.GetFromJsonAsync<JsonElement>($"{Prefix}/items:query?scope=all", Token))
                .GetProperty("items")
                .EnumerateArray()
                .ToArray();
            var sunset = allItems.Single(i => i.GetProperty("title").GetString() == "sunset corner");
            Assert.Equal("webp", sunset.GetProperty("format").GetString());
            using var webpThumbResp = await http.GetAsync(sunset.GetProperty("thumbnailUri").GetString()!, Token);
            Assert.Equal(HttpStatusCode.OK, webpThumbResp.StatusCode);
            Assert.Equal("image/jpeg", webpThumbResp.Content.Headers.ContentType?.MediaType);

            // 2. Single-cell top-right orange (cell 4 = '6') recalls exact match first, then 4-neighbor,
            // and excludes pure white / pure black via noise cutoff.
            var topRightOrange = await QueryTitlesAsync(http, "scope=all&color_grid=....6....................");
            Assert.True(topRightOrange.Length >= 2);
            Assert.Equal("sunset corner", topRightOrange[0]);
            Assert.Equal("near orange", topRightOrange[1]);
            Assert.DoesNotContain("pure white", topRightOrange);
            Assert.DoesNotContain("pure black", topRightOrange);

            // 3. Multi-color L2^2 anti-bias: top sky blue (cell 2 = 'b') + bottom yellow (cell 22 = '7')
            // ranks sky and sun strictly ahead of solid sky.
            var skySun = await QueryTitlesAsync(http, "scope=all&color_grid=..b...................7..");
            Assert.NotEmpty(skySun);
            Assert.Equal("sky and sun", skySun[0]);
            var solidSkyIdx = Array.IndexOf(skySun, "solid sky");
            Assert.True(solidSkyIdx < 0 || solidSkyIdx > 0);

            // 4. Line-art anti-averaging: center yellow ('7') AND center black ('0') both recall lineart gold.
            var centerYellow = await QueryTitlesAsync(http, "scope=all&color_grid=............7............");
            Assert.Contains("lineart gold", centerYellow);
            var centerBlack = await QueryTitlesAsync(http, "scope=all&color_grid=............0............");
            Assert.Contains("lineart gold", centerBlack);

            // 5. Transparent WebP anti-false-positive: 4 corners black ('0') recalls pure black,
            // never transparent sprite; center pink ('f') recalls transparent sprite.
            var cornersBlack = await QueryTitlesAsync(http, "scope=all&color_grid=0...0...............0...0");
            Assert.Contains("pure black", cornersBlack);
            Assert.DoesNotContain("transparent sprite", cornersBlack);
            var centerPink = await QueryTitlesAsync(http, "scope=all&color_grid=............f............");
            Assert.Equal("transparent sprite", centerPink[0]);

            // 6. Multi-page set same-page atomicity + metadata/tag/text composition + matchedPageIndex.
            var comic = allItems.Single(i => i.GetProperty("title").GetString() == "comic");
            var comicId = comic.GetProperty("id").GetString()!;
            using var editResp = await http.PostAsJsonAsync(
                $"{Prefix}/items/{comicId}:editGalleryItem",
                new
                {
                    title = "Hero Comic",
                    updateTags = true,
                    tags = new[] { "featured" },
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);

            // Page 0 is landscape+crimson, page 1 is portrait+cyan: landscape+cyan must NOT cross-match!
            var crossPageMismatch = await QueryTitlesAsync(
                http,
                "scope=sets&aspect_bucket=landscape&color_grid=............a............"
            );
            Assert.Empty(crossPageMismatch);

            // Portrait + cyan + tag + text matches page 1 atomically and reports matchedPageIndex = 1.
            var matchedComicJson = await http.GetFromJsonAsync<JsonElement>(
                $"{Prefix}/items:query?scope=sets&aspect_bucket=portrait&tag=featured&query=Hero&color_grid=............a............",
                Token
            );
            var matchedComic = Assert.Single(matchedComicJson.GetProperty("items").EnumerateArray());
            Assert.Equal("Hero Comic", matchedComic.GetProperty("title").GetString());
            Assert.Equal(1, matchedComic.GetProperty("matchedPageIndex").GetInt32());

            // 7. Invalid color_grid returns 400 Bad Request with INVALID_COLOR_GRID.
            using var shortGridResp = await http.GetAsync($"{Prefix}/items:query?scope=all&color_grid=abc", Token);
            Assert.Equal(HttpStatusCode.BadRequest, shortGridResp.StatusCode);
            var shortBody = await shortGridResp.Content.ReadAsStringAsync(Token);
            Assert.Contains("INVALID_COLOR_GRID", shortBody, StringComparison.Ordinal);

            using var badCharResp = await http.GetAsync(
                $"{Prefix}/items:query?scope=all&color_grid=zzzzzzzzzzzzzzzzzzzzzzzzz",
                Token
            );
            Assert.Equal(HttpStatusCode.BadRequest, badCharResp.StatusCode);

            // 8. Incremental rescan fast-path preserves cached spatial palettes.
            using var rescanResp = await http.PostAsJsonAsync(
                $"{Prefix}/origins:scanGalleryOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = root,
                    label = "Color Lab",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, rescanResp.StatusCode);
            var afterRescan = await QueryTitlesAsync(http, "scope=all&color_grid=....6....................");
            Assert.Equal("sunset corner", afterRescan[0]);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task OfficialExtensionsSupportSteamScannerGogManifestsAndDanbooruAutoFillFavoritesAndOverrides()
    {
        using var workspace = new PluginWorkspace();
        var root = Path.Combine(workspace.DirectoryPath, "ext-gallery");
        var artworksDir = Path.Combine(root, "artworks");
        var gogGamesRoot = Path.Combine(root, "gog-games");
        var gogGameDir = Path.Combine(gogGamesRoot, "Starfarer");
        var gogBonusDir = Path.Combine(gogGameDir, "Bonus", "Artbook");
        var gogShotDir = Path.Combine(gogGameDir, "Screenshots");
        var steamRoot = Path.Combine(workspace.DirectoryPath, "steam-userdata");
        var steam760 = Path.Combine(steamRoot, "userdata", "99", "760");
        var steamShots = Path.Combine(steam760, "remote", "324160", "screenshots");

        Directory.CreateDirectory(artworksDir);
        Directory.CreateDirectory(gogBonusDir);
        Directory.CreateDirectory(gogShotDir);
        Directory.CreateDirectory(steamShots);

        var localArtBytes = CreateSolidPng(36, 24, 180, 70, 90);
        var localMd5 = Convert.ToHexStringLower(MD5.HashData(localArtBytes));
        await File.WriteAllBytesAsync(Path.Combine(artworksDir, "reimu_shrine.png"), localArtBytes, Token);

        var gogManifest = """
            {
                "gameId": "1207658924",
                "rootGameId": "1207658924",
                "name": "Starfarer",
                "playTasks": [{ "isPrimary": true, "type": "FileTask", "path": "Game.exe" }]
            }
            """;
        await File.WriteAllTextAsync(Path.Combine(gogGameDir, "goggame-1207658924.info"), gogManifest, Token);
        await File.WriteAllBytesAsync(Path.Combine(gogGameDir, "Game.exe"), [0x4D, 0x5A], Token);
        await File.WriteAllBytesAsync(
            Path.Combine(gogBonusDir, "concept_01.png"),
            CreateSolidPng(32, 32, 30, 90, 140),
            Token
        );
        await File.WriteAllBytesAsync(
            Path.Combine(gogShotDir, "shot_01.png"),
            CreateSolidPng(48, 27, 40, 120, 80),
            Token
        );

        await File.WriteAllBytesAsync(
            Path.Combine(steamShots, "20261213220000_1.png"),
            CreateSolidPng(40, 22, 20, 40, 110),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(steam760, "screenshots.vdf"),
            """
            "screenshots"
            {
                "324160"
                {
                    "0"
                    {
                        "filename" "324160/screenshots/20261213220000_1.png"
                        "caption" "Steam Victory"
                        "creation" "1797199200"
                    }
                }
            }
            """,
            Token
        );

        await using var danbooruStub = await StartDanbooruStubAsync(localMd5);
        await using var app = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
            $"--Gallery:danbooru:Endpoint={danbooruStub.Urls.Single()}",
        ]);
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };

            var overview = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/gallery:inspect", Token);
            Assert.Contains(overview.GetProperty("scanners").EnumerateArray(), s =>
                s.GetProperty("id").GetString() == "steam-screenshots"
            );
            Assert.Contains(overview.GetProperty("accountProviders").EnumerateArray(), p =>
                p.GetProperty("id").GetString() == "danbooru"
            );
            Assert.Contains(overview.GetProperty("catalogs").EnumerateArray(), c =>
                c.GetProperty("id").GetString() == "danbooru" && c.GetProperty("supportsHashLookup").GetBoolean()
            );

            // Scan GOG game in Games first so IGameReferenceLookup links Gallery items automatically.
            using var gamesScanResp = await http.PostAsJsonAsync(
                "/api/plugins/lazytuihub.plugin.tuihub.games/v1/installations:scan",
                new { scanner = "discover", root = gogGamesRoot },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, gamesScanResp.StatusCode);

            using var steamScanResp = await http.PostAsJsonAsync(
                $"{Prefix}/origins:scanGalleryOrigin",
                new
                {
                    scanner = "steam-screenshots",
                    rootPath = steamRoot,
                    label = "Steam Shots",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, steamScanResp.StatusCode);

            using var discoverScanResp = await http.PostAsJsonAsync(
                $"{Prefix}/origins:scanGalleryOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = root,
                    label = "Local Art & GOG",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, discoverScanResp.StatusCode);

            var allItems = (await http.GetFromJsonAsync<JsonElement>($"{Prefix}/items:query?scope=all", Token))
                .GetProperty("items")
                .EnumerateArray()
                .ToArray();

            var gogConcept = allItems.Single(i => i.GetProperty("title").GetString() == "concept 01");
            Assert.Equal("Artwork", gogConcept.GetProperty("category").GetString());
            Assert.Equal("Starfarer", gogConcept.GetProperty("gameTitle").GetString());
            Assert.False(string.IsNullOrWhiteSpace(gogConcept.GetProperty("gameId").GetString()));

            var gogShot = allItems.Single(i => i.GetProperty("title").GetString() == "shot 01");
            Assert.Equal("Screenshot", gogShot.GetProperty("category").GetString());
            Assert.Equal("Starfarer", gogShot.GetProperty("gameTitle").GetString());

            var steamShot = allItems.Single(i => i.GetProperty("title").GetString() == "Steam Victory");
            Assert.Equal("steam:324160", steamShot.GetProperty("externalHint").GetString());

            // Auto-Fill via Danbooru MD5 lookup.
            var localArt = allItems.Single(i => i.GetProperty("title").GetString() == "reimu shrine");
            var localArtId = localArt.GetProperty("id").GetString()!;

            using var fillResp = await http.PostAsJsonAsync(
                $"{Prefix}/items/{localArtId}:fillGalleryItem",
                new { },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, fillResp.StatusCode);
            var fillBody = await fillResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(1, fillBody.GetProperty("linkedCount").GetInt32());
            var filledDetail = fillBody.GetProperty("detail");
            var filledSummary = filledDetail.GetProperty("summary");
            Assert.Equal("aki kaze", filledSummary.GetProperty("creator").GetString());
            Assert.Equal("Artwork", filledSummary.GetProperty("category").GetString());
            Assert.False(filledSummary.TryGetProperty("needsMatch", out var nm) && nm.GetBoolean());
            var link = Assert.Single(filledDetail.GetProperty("catalogLinks").EnumerateArray());
            Assert.Equal("danbooru", link.GetProperty("provider").GetString());
            Assert.Equal("5001", link.GetProperty("externalId").GetString());

            // Set user title override, then connect Danbooru account -> MD5 reconciliation preserves override.
            using var editResp = await http.PostAsJsonAsync(
                $"{Prefix}/items/{localArtId}:editGalleryItem",
                new { title = "My Custom Title" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);

            using var connectResp = await http.PostAsJsonAsync(
                $"{Prefix}/connections:connectGalleryAccount",
                new { provider = "danbooru", secret = "mika:secret-key" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, connectResp.StatusCode);
            var connectBody = await connectResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(2, connectBody.GetProperty("syncedCount").GetInt32());

            var reconciledDetail = (
                await http.GetFromJsonAsync<JsonElement>($"{Prefix}/items/{localArtId}:inspectGalleryItem", Token)
            ).GetProperty("detail");
            var reconciledSummary = reconciledDetail.GetProperty("summary");
            Assert.Equal("My Custom Title", reconciledSummary.GetProperty("title").GetString());
            Assert.True(reconciledSummary.GetProperty("hasLocal").GetBoolean());
            Assert.True(reconciledSummary.GetProperty("hasOnline").GetBoolean());
            Assert.Contains(reconciledDetail.GetProperty("overriddenFields").EnumerateArray(), f =>
                f.GetString() == "title"
            );

            var onlineItems = (await http.GetFromJsonAsync<JsonElement>($"{Prefix}/items:query?scope=online", Token))
                .GetProperty("items")
                .EnumerateArray()
                .ToArray();
            Assert.Equal(2, onlineItems.Length);
            var onlineOnly = onlineItems.Single(i => i.GetProperty("id").GetString() != localArtId);
            Assert.True(onlineOnly.GetProperty("hasOnline").GetBoolean());
            Assert.False(onlineOnly.TryGetProperty("hasLocal", out var hl) && hl.GetBoolean());
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
            await danbooruStub.StopAsync(CancellationToken.None);
        }
    }

    private static async Task<WebApplication> StartDanbooruStubAsync(string localMd5)
    {
        var expectedAuth = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("mika:secret-key"));
        var post5001 = new
        {
            id = 5001,
            md5 = localMd5,
            tag_string_artist = "aki_kaze",
            tag_string_character = "reimu",
            tag_string_copyright = "touhou",
            tag_string_general = "sky shrine",
            source = "https://example.invalid/art",
            created_at = "2026-05-01T12:00:00Z",
        };
        var post5002 = new
        {
            id = 5002,
            md5 = "0123456789abcdef0123456789abcdef",
            tag_string_artist = "haru",
            tag_string_character = "marisa",
            tag_string_copyright = "touhou",
            tag_string_general = "forest stars",
            source = "https://example.invalid/online",
            created_at = "2026-06-02T09:00:00Z",
        };

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var stub = builder.Build();
        stub.MapGet("/profile.json", (HttpContext ctx) =>
        {
            if (!string.Equals(ctx.Request.Headers.Authorization, expectedAuth, StringComparison.Ordinal))
                return Results.Unauthorized();
            return Results.Json(new { id = 77, name = "mika" });
        });
        stub.MapGet("/posts.json", (string? tags) =>
        {
            if (string.Equals(tags, $"md5:{localMd5}", StringComparison.OrdinalIgnoreCase))
                return Results.Json(new object[] { post5001 });
            if (string.Equals(tags, "ordfav:mika", StringComparison.OrdinalIgnoreCase))
                return Results.Json(new object[] { post5001, post5002 });
            return Results.Json(Array.Empty<object>());
        });
        stub.MapGet("/posts/5001.json", () => Results.Json(post5001));
        stub.MapGet("/posts/5002.json", () => Results.Json(post5002));
        await stub.StartAsync(Token);
        return stub;
    }

    private static async Task<string[]> QueryTitlesAsync(HttpClient http, string queryString)
    {
        var json = await http.GetFromJsonAsync<JsonElement>($"{Prefix}/items:query?{queryString}", Token);
        return json.GetProperty("items")
            .EnumerateArray()
            .Select(item => item.GetProperty("title").GetString() ?? string.Empty)
            .ToArray();
    }

    private static byte[] CreateImage(
        int width,
        int height,
        SKEncodedImageFormat format,
        Func<int, int, SKColor> pixelAt
    )
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var bitmap = new SKBitmap(info);
        var span = bitmap.GetPixelSpan();
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var c = pixelAt(x, y);
                var offset = (y * width + x) * 4;
                span[offset] = c.Red;
                span[offset + 1] = c.Green;
                span[offset + 2] = c.Blue;
                span[offset + 3] = c.Alpha;
            }
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(format, 100);
        return encoded.ToArray();
    }

    private static async Task<string> SignInAsync(HttpClient client, string username, string password)
    {
        using var resp = await client.PostAsJsonAsync(
            "/api/v1/sessions:authenticateUser",
            new { username, password },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await resp.Content.ReadFromJsonAsync<JsonElement>(Token);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            body.GetProperty("token").GetString()!
        );
        return body.GetProperty("space").GetString()!;
    }

    internal static byte[] CreateSolidPng(int width, int height, byte r, byte g, byte b)
    {
        var raw = new byte[height * (1 + width * 3)];
        for (var y = 0; y < height; y++)
        {
            var rowStart = y * (1 + width * 3);
            raw[rowStart] = 0;
            for (var x = 0; x < width; x++)
            {
                var px = rowStart + 1 + x * 3;
                raw[px] = r;
                raw[px + 1] = g;
                raw[px + 2] = b;
            }
        }

        byte[] compressed;
        using (var ms = new MemoryStream())
        {
            using (var zlib = new ZLibStream(ms, CompressionLevel.Fastest, leaveOpen: true))
                zlib.Write(raw, 0, raw.Length);
            compressed = ms.ToArray();
        }

        using var png = new MemoryStream();
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);

        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 2; // RGB
        WriteChunk(png, "IHDR", ihdr);
        WriteChunk(png, "IDAT", compressed);
        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        Span<byte> lenBytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBytes, data.Length);
        stream.Write(lenBytes);
        var typeBytes = Encoding.ASCII.GetBytes(type);
        stream.Write(typeBytes);
        stream.Write(data);
        var crc = ComputeCrc32(typeBytes, data);
        BinaryPrimitives.WriteUInt32BigEndian(lenBytes, crc);
        stream.Write(lenBytes);
    }

    private static uint ComputeCrc32(byte[] typeBytes, byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in typeBytes)
            crc = UpdateCrc(crc, b);
        foreach (var b in data)
            crc = UpdateCrc(crc, b);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint UpdateCrc(uint crc, byte b)
    {
        crc ^= b;
        for (var bit = 0; bit < 8; bit++)
            crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        return crc;
    }
}
