using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using LazyTuiHub.Client;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class WebHostTests
{
    private const string Admin = "admin";
    private const string Reader = "reader";
    private const string AccountHeader = "X-LazyTuiHub-Account";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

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
            $"--database={workspace.Database}",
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

            using var missingApi = await http.GetAsync("/api/web/nonexistent", Token);
            Assert.Equal(HttpStatusCode.NotFound, missingApi.StatusCode);

            using var missingV1 = await http.GetAsync("/v1/nonexistent", Token);
            Assert.Equal(HttpStatusCode.NotFound, missingV1.StatusCode);

            using var postFallback = await http.PostAsync("/settings/plugins", null, Token);
            Assert.Equal(HttpStatusCode.NotFound, postFallback.StatusCode);

            using var activePluginUi = await http.GetAsync(
                "/plugins/lazytuihub.plugin.tuihub.articles/ui/index.js",
                Token
            );
            Assert.Equal(HttpStatusCode.OK, activePluginUi.StatusCode);
            Assert.Equal("text/javascript", activePluginUi.Content.Headers.ContentType?.MediaType);
            Assert.NotNull(activePluginUi.Headers.ETag);

            using var missingPluginUi = await http.GetAsync(
                "/plugins/lazytuihub.plugin.tuihub.core/ui/index.js",
                Token
            );
            Assert.Equal(HttpStatusCode.NotFound, missingPluginUi.StatusCode);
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
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
            "--Cluster:Id=worker-1",
            $"--Cluster:Token={peerSecret}",
            "--Cluster:AllowInsecureHttp=true",
        ]);
        await worker.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(worker.Urls.Single()) };
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/web/status", Token)).StatusCode);
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", peerSecret);
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/", Token)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/api/web/status", Token)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/api/web/bootstrap", Token)).StatusCode);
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
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
        ]);
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };

            var status = await http.GetFromJsonAsync<JsonElement>("/api/web/status", Token);
            Assert.False(status.GetProperty("accessEnabled").GetBoolean());
            Assert.Equal("local", status.GetProperty("clusterId").GetString());

            var bootstrap = await http.GetFromJsonAsync<JsonElement>("/api/web/bootstrap", Token);
            var pages = bootstrap.GetProperty("pages").EnumerateArray().ToArray();
            Assert.Equal(["reader", "games"], pages.Select(page => page.GetProperty("id").GetString()).ToArray());
            var activeIds = bootstrap
                .GetProperty("activePluginIds")
                .EnumerateArray()
                .Select(item => item.GetString())
                .ToArray();
            Assert.Contains("lazytuihub.plugin.tuihub.articles", activeIds);
            Assert.Contains("lazytuihub.plugin.tuihub.rss", activeIds);
            Assert.Contains("lazytuihub.plugin.tuihub.games", activeIds);

            var nodes = await http.GetFromJsonAsync<JsonElement>("/api/web/nodes", Token);
            Assert.Equal("local", nodes.GetProperty("primary").GetProperty("id").GetString());
            Assert.Empty(nodes.GetProperty("peers").EnumerateArray());

            var workflows = await http.GetFromJsonAsync<JsonElement>("/api/web/workflows", Token);
            Assert.NotEmpty(workflows.GetProperty("nodes").EnumerateArray());
            Assert.NotEmpty(workflows.GetProperty("workflows").EnumerateArray());

            var customWorkflow = new PipelineDefinition("web.custom", [], []);
            using var saveResp = await http.PutAsJsonAsync("/api/web/workflows/web.custom", customWorkflow, Token);
            Assert.Equal(HttpStatusCode.OK, saveResp.StatusCode);
            var savedWf = await http.GetFromJsonAsync<JsonElement>("/api/web/workflows/web.custom", Token);
            Assert.Equal("web.custom", savedWf.GetProperty("name").GetString());

            var plugins = await http.GetFromJsonAsync<JsonElement>("/api/web/plugins", Token);
            Assert.NotEmpty(plugins.GetProperty("plugins").EnumerateArray());

            using var settingsResp = await http.PutAsJsonAsync(
                "/api/web/plugins/lazytuihub.plugin.tuihub.rss/settings",
                new { custom = true },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, settingsResp.StatusCode);
            var settingsJson = await settingsResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.True(settingsJson.GetProperty("restartRequired").GetBoolean());

            using var toggleResp = await http.PostAsJsonAsync(
                "/api/web/plugins/lazytuihub.plugin.tuihub.rss/enabled",
                new { enabled = true },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, toggleResp.StatusCode);

            var dao = await http.GetFromJsonAsync<JsonElement>("/api/web/dao", Token);
            Assert.NotEmpty(dao.GetProperty("providers").EnumerateArray());
            using var cleanResp = await http.PostAsJsonAsync("/api/web/dao/retention", new { action = "clean" }, Token);
            Assert.Equal(HttpStatusCode.OK, cleanResp.StatusCode);

            var caps = await http.GetFromJsonAsync<JsonElement>("/api/web/capabilities", Token);
            Assert.Contains(caps.GetProperty("groups").EnumerateArray(), group =>
                group.GetProperty("name").GetString() == "dao"
            );
            using var capExec = await http.PostAsJsonAsync("/api/web/capabilities/dao/list", new { }, Token);
            Assert.Equal(HttpStatusCode.OK, capExec.StatusCode);
            var capResult = await capExec.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.True(capResult.GetProperty("ok").GetBoolean());

            var fs = await http.GetFromJsonAsync<JsonElement>(
                $"/api/web/fs?path={Uri.EscapeDataString(browseDir)}",
                Token
            );
            var entry = Assert.Single(fs.GetProperty("entries").EnumerateArray());
            Assert.Equal("Alpha", entry.GetProperty("name").GetString());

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
        using var certificate = LocalCertificate();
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
            $"--database={workspace.Database}",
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
            using var anon = Client(endpoint, certificate);

            using var statusResp = await anon.GetAsync("/api/web/status", Token);
            Assert.Equal(HttpStatusCode.OK, statusResp.StatusCode);
            Assert.Contains(
                "no-store",
                statusResp.Headers.CacheControl?.ToString() ?? string.Empty,
                StringComparison.Ordinal
            );

            using var shellResp = await anon.GetAsync("/", Token);
            Assert.Equal(HttpStatusCode.OK, shellResp.StatusCode);

            using var unauthBootstrap = await anon.GetAsync("/api/web/bootstrap", Token);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthBootstrap.StatusCode);
            Assert.Contains(
                "no-store",
                unauthBootstrap.Headers.CacheControl?.ToString() ?? string.Empty,
                StringComparison.Ordinal
            );

            using var unauthGames = await anon.GetAsync("/api/plugins/lazytuihub.plugin.tuihub.games/overview", Token);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthGames.StatusCode);

            using var adminClient = Client(endpoint, certificate);
            var adminAuth = await new SessionHttpClient(adminClient).AuthenticateUserAsync(
                new() { Username = Admin, Password = password },
                Token
            );
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.Token);

            var adminBootstrap = await adminClient.GetFromJsonAsync<JsonElement>("/api/web/bootstrap", Token);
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

            using var readerClient = Client(endpoint, certificate);
            var readerAuth = await new SessionHttpClient(readerClient).AuthenticateUserAsync(
                new() { Username = Reader, Password = password },
                Token
            );
            readerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                readerAuth.Token
            );

            Assert.Equal(HttpStatusCode.Forbidden, (await readerClient.GetAsync("/api/web/plugins", Token)).StatusCode);
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await readerClient.GetAsync("/api/web/workflows", Token)).StatusCode
            );
            Assert.Equal(HttpStatusCode.Forbidden, (await readerClient.GetAsync("/api/web/nodes", Token)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await readerClient.GetAsync("/api/web/fs", Token)).StatusCode);

            readerClient.DefaultRequestHeaders.Add(AccountHeader, adminAuth.Account);
            var foreignBootstrap = await readerClient.GetFromJsonAsync<JsonElement>("/api/web/bootstrap", Token);
            Assert.Empty(foreignBootstrap.GetProperty("pages").EnumerateArray());
            Assert.Equal(HttpStatusCode.Forbidden, (await readerClient.GetAsync("/api/web/fs", Token)).StatusCode);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    private static async Task VerifySseAsync(HttpClient http, IWebEventBroadcaster broadcaster)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Token);
        cts.CancelAfter(TimeSpan.FromSeconds(10));
        using var response = await http.GetAsync(
            "/api/web/events",
            HttpCompletionOption.ResponseHeadersRead,
            cts.Token
        );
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

    private static X509Certificate2 LocalCertificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        var now = DateTimeOffset.UtcNow;
        return request.CreateSelfSigned(now.AddMinutes(-1), now.AddDays(1));
    }

    private static HttpClient Client(Uri endpoint, X509Certificate2 certificate) =>
        new(
            new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, remote, _, _) => certificate.Equals(remote),
            }
        )
        {
            BaseAddress = endpoint,
        };
}
