using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using LazyTuiHub.Client;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using LazyTuiHub.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class WebHostTests
{
    private const string Admin = "admin";
    private const string Reader = "reader";
    private const string SpaceHeader = "X-LazyTuiHub-Space";
    internal const string CustomPluginId = "lazytuihub.plugin.tests.compatibility";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    internal sealed class CustomRoutePlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            var items = registration.SpaceNode.Child("items");
            registration.MapEndpoints = endpoints =>
            {
                endpoints.MapGet("/custom-ping", () => Results.Ok(new { message = "pong" }));
                endpoints.MapPost("/protected-items/{id}", (string id) =>
                {
                    var node = items.Child(id);
                    node.Require(AccessMode.Write);
                    return Results.Ok(new { uri = node.ResolveUri() });
                });
            };
            registration.PermissionProviders.Add(_ => new TestReadOnlyPermissionProvider());
        }
    }

    [Fact]
    public async Task WebHostServesDevShellAssetsWithEtagAndSpaFallbackWhileKeepingApiNotFound()
    {
        using var workspace = new PluginWorkspace();
        var devRoot = Path.Combine(workspace.DirectoryPath, "web-dist");
        Directory.CreateDirectory(Path.Combine(devRoot, "assets"));
        await File.WriteAllTextAsync(Path.Combine(devRoot, "index.html"), "<!doctype html><div id='app'></div>", Token);
        await File.WriteAllTextAsync(Path.Combine(devRoot, "assets", "app.js"), "console.log('shell');", Token);

        await using var app = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
            $"--LAZYTUIHUB_WEB_DEV_ROOT={devRoot}",
        ]);
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };

            using var root = await http.GetAsync("/", Token);
            Assert.Equal(HttpStatusCode.OK, root.StatusCode);
            Assert.Equal("text/html", root.Content.Headers.ContentType?.MediaType);
            var etag = Assert.Single(root.Headers.GetValues("ETag"));
            Assert.Contains("id='app'", await root.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);

            using var conditional = new HttpRequestMessage(HttpMethod.Get, "/");
            conditional.Headers.TryAddWithoutValidation("If-None-Match", etag);
            using var notModified = await http.SendAsync(conditional, Token);
            Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);

            using var asset = await http.GetAsync("/assets/app.js", Token);
            Assert.Equal(HttpStatusCode.OK, asset.StatusCode);
            Assert.Equal("text/javascript", asset.Content.Headers.ContentType?.MediaType);
            Assert.Contains(
                "immutable",
                asset.Headers.CacheControl?.ToString() ?? string.Empty,
                StringComparison.Ordinal
            );

            using var missingAsset = await http.GetAsync("/assets/missing.js", Token);
            Assert.Equal(HttpStatusCode.NotFound, missingAsset.StatusCode);

            using var spaRoute = await http.GetAsync("/settings/plugins", Token);
            Assert.Equal(HttpStatusCode.OK, spaRoute.StatusCode);
            Assert.Contains("id='app'", await spaRoute.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);

            using var pluginSpaRoute = await http.GetAsync("/plugins/lazytuihub.plugin.tuihub.articles/reader", Token);
            Assert.Equal(HttpStatusCode.OK, pluginSpaRoute.StatusCode);
            Assert.Contains(
                "id='app'",
                await pluginSpaRoute.Content.ReadAsStringAsync(Token),
                StringComparison.Ordinal
            );

            using var pluginDeepSpaRoute = await http.GetAsync(
                "/plugins/lazytuihub.plugin.tuihub.games/games/123",
                Token
            );
            Assert.Equal(HttpStatusCode.OK, pluginDeepSpaRoute.StatusCode);
            Assert.Contains(
                "id='app'",
                await pluginDeepSpaRoute.Content.ReadAsStringAsync(Token),
                StringComparison.Ordinal
            );

            using var missingApi = await http.GetAsync("/api/v1/nonexistent", Token);
            Assert.Equal(HttpStatusCode.NotFound, missingApi.StatusCode);

            using var missingPluginApi = await http.GetAsync(
                "/api/plugins/lazytuihub.plugin.tuihub.games/v1/nonexistent",
                Token
            );
            Assert.Equal(HttpStatusCode.NotFound, missingPluginApi.StatusCode);

            using var postFallback = await http.PostAsync("/settings/plugins", null, Token);
            Assert.Equal(HttpStatusCode.NotFound, postFallback.StatusCode);

            using var activePluginAsset = await http.GetAsync(
                "/plugins/lazytuihub.plugin.tuihub.articles/assets/index.js",
                Token
            );
            Assert.Equal(HttpStatusCode.OK, activePluginAsset.StatusCode);
            Assert.Equal("text/javascript", activePluginAsset.Content.Headers.ContentType?.MediaType);
            Assert.NotNull(activePluginAsset.Headers.ETag);

            using var activeCalendarAsset = await http.GetAsync(
                "/plugins/lazytuihub.plugin.tuihub.calendar/assets/index.js",
                Token
            );
            Assert.Equal(HttpStatusCode.OK, activeCalendarAsset.StatusCode);
            Assert.Equal("text/javascript", activeCalendarAsset.Content.Headers.ContentType?.MediaType);
            Assert.NotNull(activeCalendarAsset.Headers.ETag);

            using var missingPluginAsset = await http.GetAsync(
                "/plugins/lazytuihub.plugin.tuihub.core/assets/index.js",
                Token
            );
            Assert.Equal(HttpStatusCode.NotFound, missingPluginAsset.StatusCode);

            using var missingArticlesAsset = await http.GetAsync(
                "/plugins/lazytuihub.plugin.tuihub.articles/assets/missing.js",
                Token
            );
            Assert.Equal(HttpStatusCode.NotFound, missingArticlesAsset.StatusCode);

            using var bareAssetsSegment = await http.GetAsync(
                "/plugins/lazytuihub.plugin.tuihub.articles/assets",
                Token
            );
            Assert.Equal(HttpStatusCode.NotFound, bareAssetsSegment.StatusCode);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task WorkerModeNeverMapsWebUiOrWebApi()
    {
        using var workspace = new PluginWorkspace();
        var peerSecret = Guid.NewGuid().ToString("N");
        await using var worker = ApplicationHost.Create([
            "--worker=true",
            "--urls=http://127.0.0.1:0",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
            "--Cluster:Id=worker-1",
            $"--Cluster:Token={peerSecret}",
            "--Cluster:AllowInsecureHttp=true",
        ]);
        await worker.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(worker.Urls.Single()) };
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await http.GetAsync("/api/v1/workspace:inspectWorkspaceStatus", Token)).StatusCode
            );
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/", Token)).StatusCode);

            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", peerSecret);
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/", Token)).StatusCode);
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await http.GetAsync("/api/v1/workspace:inspectWorkspaceStatus", Token)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await http.GetAsync("/api/v1/workspace:bootstrap", Token)).StatusCode
            );

            var workerReport = await new WorkerHttpClient(http).DescribeWorkerAsync(Token);
            Assert.Equal("worker-1", workerReport.Instance);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task WebApiCoversBootstrapNodesWorkflowsPluginsDaoCapabilitiesFsAndSse()
    {
        using var workspace = new PluginWorkspace();
        var browseDir = Path.Combine(workspace.DirectoryPath, "browse");
        var childDir = Path.Combine(browseDir, "Alpha");
        Directory.CreateDirectory(childDir);

        await using var app = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
        ]);
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };

            var status = await http.GetFromJsonAsync<JsonElement>("/api/v1/workspace:inspectWorkspaceStatus", Token);
            Assert.False(status.TryGetProperty("accessEnabled", out var accessEnabled) && accessEnabled.GetBoolean());
            Assert.Equal("local", status.GetProperty("clusterId").GetString());

            var bootstrap = await http.GetFromJsonAsync<JsonElement>("/api/v1/workspace:bootstrap", Token);
            Assert.False(bootstrap.TryGetProperty("plugins", out _));
            var pages = bootstrap.GetProperty("pages").EnumerateArray().ToArray();
            Assert.Equal(
                ["reader", "games", "gallery", "audio", "calendar"],
                pages.Select(page => page.GetProperty("id").GetString()).ToArray()
            );
            Assert.Equal("阅读", pages[0].GetProperty("localizedTitles").GetProperty("zh-CN").GetString());
            Assert.Equal("游戏库", pages[1].GetProperty("localizedTitles").GetProperty("zh-CN").GetString());
            Assert.Equal("图库", pages[2].GetProperty("localizedTitles").GetProperty("zh-CN").GetString());
            Assert.Equal("音频库", pages[3].GetProperty("localizedTitles").GetProperty("zh-CN").GetString());
            Assert.Equal("日历", pages[4].GetProperty("localizedTitles").GetProperty("zh-CN").GetString());
            Assert.All(pages, page =>
                Assert.StartsWith("/plugins/", page.GetProperty("entryUri").GetString(), StringComparison.Ordinal)
            );
            Assert.All(pages, page =>
                Assert.Contains("/assets/", page.GetProperty("entryUri").GetString(), StringComparison.Ordinal)
            );
            Assert.Equal(
                "/plugins/lazytuihub.plugin.tuihub.calendar/assets/index.js",
                pages[4].GetProperty("entryUri").GetString()
            );
            var activeIds = bootstrap
                .GetProperty("activePluginIds")
                .EnumerateArray()
                .Select(item => item.GetString())
                .ToArray();
            Assert.Contains("lazytuihub.plugin.tuihub.articles", activeIds);
            Assert.Contains("lazytuihub.plugin.tuihub.rss", activeIds);
            Assert.Contains("lazytuihub.plugin.tuihub.games", activeIds);
            Assert.Contains("lazytuihub.plugin.tuihub.gallery", activeIds);
            Assert.Contains("lazytuihub.plugin.tuihub.audio", activeIds);
            Assert.Contains("lazytuihub.plugin.tuihub.calendar", activeIds);

            var nodes = await http.GetFromJsonAsync<JsonElement>("/api/v1/cluster:inspect", Token);
            Assert.Equal("local", nodes.GetProperty("primary").GetProperty("id").GetString());
            Assert.False(nodes.TryGetProperty("peers", out var peers) && peers.GetArrayLength() > 0);

            var workflows = await http.GetFromJsonAsync<JsonElement>("/api/v1/workflows:inspectWorkflowCatalog", Token);
            Assert.NotEmpty(workflows.GetProperty("nodes").EnumerateArray());
            Assert.NotEmpty(workflows.GetProperty("workflows").EnumerateArray());

            using var saveResp = await http.PostAsJsonAsync(
                "/api/v1/workflows:saveWorkflow",
                new { definition = new { workflow = "web.custom" } },
                Token
            );
            Assert.Equal(HttpStatusCode.NotFound, saveResp.StatusCode);
            var ingestWf = await http.GetFromJsonAsync<JsonElement>(
                "/api/v1/workflows/rss.ingest:inspectWorkflow",
                Token
            );
            Assert.Equal("rss.ingest", ingestWf.GetProperty("workflow").GetProperty("workflow").GetString());
            Assert.NotEmpty(
                ingestWf.GetProperty("workflow").GetProperty("definition").GetProperty("outputs").EnumerateArray()
            );

            var plugins = await http.GetFromJsonAsync<JsonElement>("/api/v1/plugins:inspectPluginCatalog", Token);
            Assert.NotEmpty(plugins.GetProperty("plugins").EnumerateArray());

            using var invalidSettingsResp = await http.PostAsJsonAsync(
                "/api/v1/plugins/lazytuihub.plugin.tuihub.rss:configurePluginSettings",
                new { settingsJson = "[1,2]" },
                Token
            );
            Assert.Equal(HttpStatusCode.BadRequest, invalidSettingsResp.StatusCode);

            using var settingsResp = await http.PostAsJsonAsync(
                "/api/v1/plugins/lazytuihub.plugin.tuihub.rss:configurePluginSettings",
                new { settingsJson = "{\"custom\":true}" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, settingsResp.StatusCode);
            var settingsJson = await settingsResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.True(settingsJson.GetProperty("restartRequired").GetBoolean());

            using var enableResp = await http.PostAsJsonAsync(
                "/api/v1/plugins/lazytuihub.plugin.tuihub.rss:enablePlugin",
                new { },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, enableResp.StatusCode);
            var enableJson = await enableResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.True(enableJson.GetProperty("enabled").GetBoolean());
            Assert.True(enableJson.GetProperty("restartRequired").GetBoolean());

            var caps = await http.GetFromJsonAsync<JsonElement>("/api/v1/capabilities:inspect", Token);
            Assert.Contains(caps.GetProperty("groups").EnumerateArray(), group =>
                group.GetProperty("group").GetString() == "plugins"
            );
            using var capExec = await http.PostAsJsonAsync(
                "/api/v1/capabilities:invokeCapability",
                new { group = "plugins", action = "list" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, capExec.StatusCode);
            var capResult = await capExec.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.True(capResult.GetProperty("ok").GetBoolean());
            Assert.False(string.IsNullOrWhiteSpace(capResult.GetProperty("resultJson").GetString()));

            using var removeDataResp = await http.PostAsJsonAsync(
                "/api/v1/plugins/lazytuihub.plugin.tests.nonexistent:removePluginData",
                new { },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, removeDataResp.StatusCode);
            var removeDataJson = await removeDataResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.False(removeDataJson.GetProperty("removed").GetBoolean());

            using var removeMetaResp = await http.PostAsJsonAsync(
                "/api/v1/plugins/lazytuihub.plugin.tests.nonexistent:removePluginMetadata",
                new { },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, removeMetaResp.StatusCode);
            var removeMetaJson = await removeMetaResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.False(removeMetaJson.GetProperty("removed").GetBoolean());

            var fs = await http.GetFromJsonAsync<JsonElement>(
                $"/api/v1/filesystem:browse?path={Uri.EscapeDataString(browseDir)}",
                Token
            );
            var entry = Assert.Single(fs.GetProperty("entries").EnumerateArray());
            Assert.Equal("Alpha", entry.GetProperty("displayName").GetString());

            await VerifySseAsync(http, app.Services.GetRequiredService<IWebEventBroadcaster>());
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task AccessControlProtectsWebApiAndFiltersBootstrapPagesOverHttps()
    {
        using var workspace = new PluginWorkspace();
        using var certificate = TestTls.CreateLocalCertificate();
        var certFile = Path.Combine(workspace.DirectoryPath, "loopback.pfx");
        var password = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(certFile, certificate.Export(X509ContentType.Pkcs12, password), Token);

        var devRoot = Path.Combine(workspace.DirectoryPath, "web-dist");
        Directory.CreateDirectory(devRoot);
        await File.WriteAllTextAsync(Path.Combine(devRoot, "index.html"), "<!doctype html>shell", Token);

        await using var app = ApplicationHost.Create([
            "--Access:Enabled=true",
            $"--Access:AdminUser={Admin}",
            $"--Access:AdminPassword={password}",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
            $"--LAZYTUIHUB_WEB_DEV_ROOT={devRoot}",
            "--Kestrel:Endpoints:Main:Url=https://127.0.0.1:0",
            $"--Kestrel:Endpoints:Main:Certificate:Path={certFile}",
            $"--Kestrel:Endpoints:Main:Certificate:Password={password}",
        ]);
        await app.StartAsync(Token);
        try
        {
            var endpoint = new Uri(app.Urls.Single());
            using var anon = TestTls.CreateClient(endpoint, certificate);

            using var statusResp = await anon.GetAsync("/api/v1/workspace:inspectWorkspaceStatus", Token);
            Assert.Equal(HttpStatusCode.OK, statusResp.StatusCode);
            Assert.Contains(
                "no-store",
                statusResp.Headers.CacheControl?.ToString() ?? string.Empty,
                StringComparison.Ordinal
            );

            using var shellResp = await anon.GetAsync("/", Token);
            Assert.Equal(HttpStatusCode.OK, shellResp.StatusCode);

            using var pluginPageResp = await anon.GetAsync("/plugins/lazytuihub.plugin.tuihub.articles/reader", Token);
            Assert.Equal(HttpStatusCode.OK, pluginPageResp.StatusCode);

            using var pluginAssetResp = await anon.GetAsync(
                "/plugins/lazytuihub.plugin.tuihub.articles/assets/index.js",
                Token
            );
            Assert.Equal(HttpStatusCode.OK, pluginAssetResp.StatusCode);

            using var unauthBootstrap = await anon.GetAsync("/api/v1/workspace:bootstrap", Token);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthBootstrap.StatusCode);
            Assert.Contains(
                "no-store",
                unauthBootstrap.Headers.CacheControl?.ToString() ?? string.Empty,
                StringComparison.Ordinal
            );

            using var unauthGames = await anon.GetAsync(
                "/api/plugins/lazytuihub.plugin.tuihub.games/v1/library:inspect",
                Token
            );
            Assert.Equal(HttpStatusCode.Unauthorized, unauthGames.StatusCode);

            using var adminClient = TestTls.CreateClient(endpoint, certificate);
            var adminAuth = await new SessionHttpClient(adminClient).AuthenticateUserAsync(
                new() { Username = Admin, Password = password },
                Token
            );
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.Token);

            var adminBootstrap = await adminClient.GetFromJsonAsync<JsonElement>("/api/v1/workspace:bootstrap", Token);
            Assert.Equal(Admin, adminBootstrap.GetProperty("session").GetProperty("username").GetString());
            Assert.True(adminBootstrap.GetProperty("session").GetProperty("canManageOperations").GetBoolean());

            await workspace.SuccessAsync(
                "access",
                "create-user",
                "--Access:Enabled=true",
                $"--Access:Session={adminAuth.Token}",
                $"--username={Reader}",
                $"--Access:Password={password}"
            );

            using var readerClient = TestTls.CreateClient(endpoint, certificate);
            var readerAuth = await new SessionHttpClient(readerClient).AuthenticateUserAsync(
                new() { Username = Reader, Password = password },
                Token
            );
            readerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                readerAuth.Token
            );

            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await readerClient.GetAsync("/api/v1/plugins:inspectPluginCatalog", Token)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await readerClient.GetAsync("/api/v1/workflows:inspectWorkflowCatalog", Token)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await readerClient.GetAsync("/api/v1/cluster:inspect", Token)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.OK,
                (await adminClient.GetAsync("/api/v1/filesystem:browse", Token)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await readerClient.GetAsync("/api/v1/filesystem:browse", Token)).StatusCode
            );

            readerClient.DefaultRequestHeaders.Add(SpaceHeader, adminAuth.Space);
            var foreignBootstrap = await readerClient.GetFromJsonAsync<JsonElement>(
                "/api/v1/workspace:bootstrap",
                Token
            );
            Assert.False(
                foreignBootstrap.TryGetProperty("pages", out var foreignPages) && foreignPages.GetArrayLength() > 0
            );
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await readerClient.GetAsync("/api/v1/filesystem:browse", Token)).StatusCode
            );
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task CustomNonAipPluginRouteRespectsPluginPrefixAccessControlAndDisablement()
    {
        using var workspace = new PluginWorkspace();
        using var certificate = TestTls.CreateLocalCertificate();
        var certFile = Path.Combine(workspace.DirectoryPath, "loopback.pfx");
        var password = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(certFile, certificate.Export(X509ContentType.Pkcs12, password), Token);

        var testAssembly = typeof(CustomRoutePlugin).Assembly.Location;
        var testAssemblyFile = Path.GetFileName(testAssembly);
        var pluginFolder = Path.Combine(workspace.Plugins, CustomPluginId);
        Directory.CreateDirectory(pluginFolder);
        File.Copy(testAssembly, Path.Combine(pluginFolder, testAssemblyFile));
        var selected = workspace
            .ReadPlugins()
            .Where(spec => spec.Id != "lazytuihub.plugin.tuihub.games")
            .Select(spec => new PluginSelection(spec.Id, Path.GetFileName(spec.Assembly), spec.Required))
            .Append(new PluginSelection(CustomPluginId, testAssemblyFile))
            .ToArray();
        await File.WriteAllTextAsync(
            Path.Combine(workspace.Plugins, PluginManifest.FileName),
            PluginManifest.Format(selected),
            Token
        );

        string[] hostArgs =
        [
            "--Access:Enabled=true",
            $"--Access:AdminUser={Admin}",
            $"--Access:AdminPassword={password}",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
            "--Kestrel:Endpoints:Plain:Url=http://127.0.0.1:0",
            "--Kestrel:Endpoints:Secure:Url=https://127.0.0.1:0",
            $"--Kestrel:Endpoints:Secure:Certificate:Path={certFile}",
            $"--Kestrel:Endpoints:Secure:Certificate:Password={password}",
        ];
        const string route = $"/api/plugins/{CustomPluginId}/custom-ping";

        await using (var app = ApplicationHost.Create(hostArgs))
        {
            await app.StartAsync(Token);
            try
            {
                var httpUrl = new Uri(app.Urls.Single(url => url.StartsWith("http://", StringComparison.Ordinal)));
                var httpsUrl = new Uri(app.Urls.Single(url => url.StartsWith("https://", StringComparison.Ordinal)));

                using var plainHttp = new HttpClient { BaseAddress = httpUrl };
                using var insecure = await plainHttp.GetAsync(route, Token);
                Assert.Equal(HttpStatusCode.Forbidden, insecure.StatusCode);

                using var anonHttps = TestTls.CreateClient(httpsUrl, certificate);
                using var unauth = await anonHttps.GetAsync(route, Token);
                Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

                using var adminClient = TestTls.CreateClient(httpsUrl, certificate);
                var session = await new SessionHttpClient(adminClient).AuthenticateUserAsync(
                    new() { Username = Admin, Password = password },
                    Token
                );
                adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                    "Bearer",
                    session.Token
                );

                var payload = await adminClient.GetFromJsonAsync<JsonElement>(route, Token);
                Assert.Equal("pong", payload.GetProperty("message").GetString());

                app.Services.GetRequiredService<PluginRuntime>().SetEnabled(CustomPluginId, false);
            }
            finally
            {
                await app.StopAsync(CancellationToken.None);
            }
        }

        await using var disabledApp = ApplicationHost.Create(hostArgs);
        await disabledApp.StartAsync(Token);
        try
        {
            var httpsUrl = new Uri(
                disabledApp.Urls.Single(url => url.StartsWith("https://", StringComparison.Ordinal))
            );
            using var adminClient = TestTls.CreateClient(httpsUrl, certificate);
            var session = await new SessionHttpClient(adminClient).AuthenticateUserAsync(
                new() { Username = Admin, Password = password },
                Token
            );
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);

            using var disabledResponse = await adminClient.GetAsync(route, Token);
            Assert.Equal(HttpStatusCode.NotFound, disabledResponse.StatusCode);
        }
        finally
        {
            await disabledApp.StopAsync(CancellationToken.None);
        }
    }

    private static async Task VerifySseAsync(HttpClient http, IWebEventBroadcaster broadcaster)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Token);
        cts.CancelAfter(TimeSpan.FromSeconds(10));
        using var response = await http.GetAsync("/api/v1/events", HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(stream);

        var connected = await reader.ReadLineAsync(cts.Token);
        Assert.Equal(": connected", connected);
        _ = await reader.ReadLineAsync(cts.Token);

        broadcaster.Publish("test.plugin", "item.updated", new { id = "42" });

        string? dataLine = null;
        while (dataLine is null)
        {
            var line = await reader.ReadLineAsync(cts.Token);
            Assert.NotNull(line);
            if (line.StartsWith("data: ", StringComparison.Ordinal))
                dataLine = line["data: ".Length..];
        }
        using var payload = JsonDocument.Parse(dataLine);
        Assert.Equal("test.plugin", payload.RootElement.GetProperty("pluginId").GetString());
        Assert.Equal("item.updated", payload.RootElement.GetProperty("type").GetString());
        Assert.Equal("42", payload.RootElement.GetProperty("payload").GetProperty("id").GetString());
    }
}
