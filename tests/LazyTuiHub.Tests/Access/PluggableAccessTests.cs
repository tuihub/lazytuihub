using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using LazyTuiHub.Client;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class PluggableAccessTests
{
    private const string Admin = "admin";
    private const string Alice = "alice";
    private const string SpaceHeader = "X-LazyTuiHub-Space";
    private const string ProxySecretHeader = "X-LazyTuiHub-Proxy-Secret";
    private const string RemoteUserHeader = "Remote-User";
    private const string RemoteGroupsHeader = "Remote-Groups";
    private const string GamesPluginId = "lazytuihub.plugin.tuihub.games";
    private const string GalleryPluginId = "lazytuihub.plugin.tuihub.gallery";
    private const string GamesPrefix = "/api/plugins/lazytuihub.plugin.tuihub.games/v1";
    private const string CalendarPrefix = "/api/plugins/lazytuihub.plugin.tuihub.calendar/v1";
    private const string GalleryPrefix = "/api/plugins/lazytuihub.plugin.tuihub.gallery/v1";
    private const string BootstrapPath = "/api/v1/workspace:bootstrap";
    private const string AddWorkspaceSpacePath = "/api/v1/workspace:addWorkspaceSpace";
    private const string AccessInspectPath = "/api/v1/access:inspect";
    private const string ConfigureGrantPath = "/api/v1/access:configureAccessGrant";
    private const string OnePixelPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4z8AAAAMBAQDJ/pLvAAAAAElFTkSuQmCC";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LocalMultiWorkspaceIsolatesDataAndUpgradesToAuthenticatedModeWithoutDataLoss()
    {
        using var workspace = new PluginWorkspace();
        await using (
            var localApp = ApplicationHost.Create([
                "--urls=http://127.0.0.1:0",
                $"--database={workspace.Database}",
                $"--plugin-directory={workspace.Plugins}",
            ])
        )
        {
            await localApp.StartAsync(Token);
            try
            {
                using var http = new HttpClient { BaseAddress = new(localApp.Urls.Single()) };
                using var seedLocal = await http.PostAsJsonAsync(
                    $"{GamesPrefix}/games:addGame",
                    new { title = "Local Seed Chronicle" },
                    Token
                );
                Assert.Equal(HttpStatusCode.OK, seedLocal.StatusCode);

                using var createSpace = await http.PostAsJsonAsync(
                    AddWorkspaceSpacePath,
                    new { displayName = "Archive Library", spaceId = "archive" },
                    Token
                );
                Assert.Equal(HttpStatusCode.OK, createSpace.StatusCode);
                var createdSpace = await createSpace.Content.ReadFromJsonAsync<JsonElement>(Token);
                Assert.Equal("archive", createdSpace.GetProperty("space").GetProperty("spaceId").GetString());

                var boot = await http.GetFromJsonAsync<JsonElement>(BootstrapPath, Token);
                var spaces = boot.GetProperty("accessibleSpaces")
                    .EnumerateArray()
                    .Select(item => item.GetProperty("spaceId").GetString())
                    .ToArray();
                Assert.Contains(ResourceAccess.LocalSpace, spaces);
                Assert.Contains("archive", spaces);

                http.DefaultRequestHeaders.Add(SpaceHeader, "archive");
                var archiveQueryBefore = await http.GetFromJsonAsync<JsonElement>(
                    "/api/v1/workspace:query?query=Local",
                    Token
                );
                Assert.False(archiveQueryBefore.TryGetProperty("hits", out var hidden) && hidden.GetArrayLength() > 0);

                using var seedArchive = await http.PostAsJsonAsync(
                    $"{GamesPrefix}/games:addGame",
                    new { title = "Archive Exclusive Title" },
                    Token
                );
                Assert.Equal(HttpStatusCode.OK, seedArchive.StatusCode);
                var archiveQueryAfter = await http.GetFromJsonAsync<JsonElement>(
                    "/api/v1/workspace:query?query=Archive",
                    Token
                );
                Assert.Single(archiveQueryAfter.GetProperty("hits").EnumerateArray());

                http.DefaultRequestHeaders.Remove(SpaceHeader);
                var localQuery = await http.GetFromJsonAsync<JsonElement>(
                    "/api/v1/workspace:query?query=Archive",
                    Token
                );
                Assert.False(localQuery.TryGetProperty("hits", out var leaked) && leaked.GetArrayLength() > 0);
            }
            finally
            {
                await localApp.StopAsync(CancellationToken.None);
            }
        }

        using var cert = TestTls.CreateLocalCertificate();
        var (certPath, password) = await ExportCertAsync(workspace, cert);
        await using var authApp = ApplicationHost.Create([
            .. HttpsAuthArgs(workspace, certPath, password),
            $"--Access:AdminUser={Admin}",
            $"--Access:AdminPassword={password}",
        ]);
        await authApp.StartAsync(Token);
        try
        {
            using var adminClient = TestTls.CreateClient(new(authApp.Urls.Single()), cert);
            var space = await SignInAsync(adminClient, Admin, password);
            Assert.Equal(ResourceAccess.LocalSpace, space);

            var upgradedSearch = await adminClient.GetFromJsonAsync<JsonElement>(
                "/api/v1/workspace:query?query=Local",
                Token
            );
            var preservedHit = Assert.Single(upgradedSearch.GetProperty("hits").EnumerateArray());
            Assert.Equal("Local Seed Chronicle", preservedHit.GetProperty("title").GetString());
        }
        finally
        {
            await authApp.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task ForwardAuthRejectsUntrustedHeadersAndGroupPolicyEnforcesExplicitDeny()
    {
        using var workspace = new PluginWorkspace();
        using var cert = TestTls.CreateLocalCertificate();
        var (certPath, password) = await ExportCertAsync(workspace, cert);

        Assert.Throws<OptionsValidationException>(() =>
            ApplicationHost.Create([
                .. HttpsAuthArgs(workspace, certPath, password),
                "--Access:Session:Enabled=false",
                "--Access:ForwardAuth:Enabled=true",
            ])
        );

        var proxySecret = Guid.NewGuid().ToString("N");
        await using var app = ApplicationHost.Create([
            .. HttpsAuthArgs(workspace, certPath, password),
            "--Access:Session:Enabled=false",
            "--Access:ForwardAuth:Enabled=true",
            "--Access:ForwardAuth:TrustedProxies:0=127.0.0.1/32",
            $"--Access:ForwardAuth:SharedSecret={proxySecret}",
            "--Access:PermissionProvider=group-policy",
            "--Access:AdminUser=boss",
        ]);
        await app.StartAsync(Token);
        try
        {
            var endpoint = new Uri(app.Urls.Single());
            using var anon = TestTls.CreateClient(endpoint, cert);
            var status = await anon.GetFromJsonAsync<JsonElement>("/api/v1/workspace:inspectWorkspaceStatus", Token);
            Assert.Equal("none", status.GetProperty("authDescriptor").GetProperty("mode").GetString());
            Assert.Equal("forward-auth", status.GetProperty("authDescriptor").GetProperty("providerId").GetString());

            using var spoofReq = new HttpRequestMessage(HttpMethod.Get, BootstrapPath);
            spoofReq.Headers.Add(RemoteUserHeader, "boss");
            using var spoofResp = await anon.SendAsync(spoofReq, Token);
            Assert.Equal(HttpStatusCode.Forbidden, spoofResp.StatusCode);

            using var bossClient = TestTls.CreateClient(endpoint, cert);
            bossClient.DefaultRequestHeaders.Add(ProxySecretHeader, proxySecret);
            bossClient.DefaultRequestHeaders.Add(RemoteUserHeader, "boss");
            bossClient.DefaultRequestHeaders.Add(RemoteGroupsHeader, "parents");

            var bossBoot = await bossClient.GetFromJsonAsync<JsonElement>(BootstrapPath, Token);
            Assert.Equal("boss", bossBoot.GetProperty("session").GetProperty("username").GetString());
            Assert.Equal("forward-auth", bossBoot.GetProperty("session").GetProperty("authProviderId").GetString());

            using var createFamily = await bossClient.PostAsJsonAsync(
                AddWorkspaceSpacePath,
                new
                {
                    displayName = "Family Space",
                    spaceId = "family",
                    shared = true,
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, createFamily.StatusCode);

            var familyRoot = ResourceUri.SpaceRoot("family");
            var familyGames = ResourceUri.PluginInSpace(GamesPluginId, "family");
            await PostGrantAsync(bossClient, "parents", familyRoot, "all", subjectKind: "group");
            await PostGrantAsync(bossClient, "kids", familyRoot, "read", subjectKind: "group");
            await PostGrantAsync(bossClient, "kids", familyGames, "read", subjectKind: "group", denied: true);
            await PostGrantAsync(bossClient, "boss", familyRoot, "none");

            bossClient.DefaultRequestHeaders.Add(SpaceHeader, "family");
            using var addGame = await bossClient.PostAsJsonAsync(
                $"{GamesPrefix}/games:addGame",
                new { title = "Mature RPG" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addGame.StatusCode);

            using var addCal = await bossClient.PostAsJsonAsync(
                $"{CalendarPrefix}/calendars",
                new
                {
                    displayName = "Family Schedule",
                    color = "#10b981",
                    timeZone = "UTC",
                    visible = true,
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addCal.StatusCode);

            using var kidClient = TestTls.CreateClient(endpoint, cert);
            kidClient.DefaultRequestHeaders.Add(ProxySecretHeader, proxySecret);
            kidClient.DefaultRequestHeaders.Add(RemoteUserHeader, "timmy");
            kidClient.DefaultRequestHeaders.Add(RemoteGroupsHeader, "kids");
            kidClient.DefaultRequestHeaders.Add(SpaceHeader, "family");

            var kidBoot = await kidClient.GetFromJsonAsync<JsonElement>(BootstrapPath, Token);
            Assert.Contains(kidBoot.GetProperty("accessibleSpaces").EnumerateArray(), item =>
                item.GetProperty("spaceId").GetString() == "family"
            );

            var kidCalendars = await kidClient.GetFromJsonAsync<JsonElement>($"{CalendarPrefix}/calendars", Token);
            Assert.Contains(kidCalendars.GetProperty("calendars").EnumerateArray(), cal =>
                cal.GetProperty("displayName").GetString() == "Family Schedule"
            );

            var kidGames = await kidClient.GetFromJsonAsync<JsonElement>($"{GamesPrefix}/shelf:query", Token);
            Assert.False(kidGames.TryGetProperty("items", out var gameItems) && gameItems.GetArrayLength() > 0);

            var kidSearch = await kidClient.GetFromJsonAsync<JsonElement>(
                "/api/v1/workspace:query?query=Mature",
                Token
            );
            Assert.False(kidSearch.TryGetProperty("hits", out var deniedHits) && deniedHits.GetArrayLength() > 0);

            using var kidWrite = await kidClient.PostAsJsonAsync(
                $"{CalendarPrefix}/calendars",
                new { displayName = "Blocked Write", color = "#ef4444" },
                Token
            );
            Assert.Equal(HttpStatusCode.Forbidden, kidWrite.StatusCode);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task ScopedApiKeyEnforcesCeilingPinnedSpaceAndImmediateRevocation()
    {
        using var workspace = new PluginWorkspace();
        using var cert = TestTls.CreateLocalCertificate();
        var (certPath, password) = await ExportCertAsync(workspace, cert);

        await using var app = ApplicationHost.Create([
            .. HttpsAuthArgs(workspace, certPath, password),
            $"--Access:AdminUser={Admin}",
            $"--Access:AdminPassword={password}",
        ]);
        await app.StartAsync(Token);
        try
        {
            var endpoint = new Uri(app.Urls.Single());
            using var adminClient = TestTls.CreateClient(endpoint, cert);
            _ = await SignInAsync(adminClient, Admin, password);

            using var createWork = await adminClient.PostAsJsonAsync(
                AddWorkspaceSpacePath,
                new { displayName = "Work Space", spaceId = "work" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, createWork.StatusCode);

            adminClient.DefaultRequestHeaders.Add(SpaceHeader, "work");
            using var addWorkGame = await adminClient.PostAsJsonAsync(
                $"{GamesPrefix}/games:addGame",
                new { title = "Work Demo Build" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addWorkGame.StatusCode);
            adminClient.DefaultRequestHeaders.Remove(SpaceHeader);

            using var issueResp = await adminClient.PostAsJsonAsync(
                "/api/v1/access:issueAccessApiKey",
                new
                {
                    displayName = "CI Read Key",
                    maxMode = "read",
                    scopedSpace = "work",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, issueResp.StatusCode);
            var issued = await issueResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            var rawKey = issued.GetProperty("token").GetString()!;
            var keyId = issued.GetProperty("apiKey").GetProperty("keyId").GetString()!;
            Assert.StartsWith("lthk_", rawKey, StringComparison.Ordinal);

            using var keyClient = TestTls.CreateClient(endpoint, cert);
            keyClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", rawKey);

            var keyBoot = await keyClient.GetFromJsonAsync<JsonElement>(BootstrapPath, Token);
            var keySession = keyBoot.GetProperty("session");
            Assert.Equal("work", keySession.GetProperty("space").GetString());
            Assert.Equal("read", keySession.GetProperty("maxMode").GetString());
            Assert.Equal("api-key", keySession.GetProperty("authProviderId").GetString());
            Assert.False(keySession.TryGetProperty("managesSpace", out var manages) && manages.GetBoolean());

            var keyQuery = await keyClient.GetFromJsonAsync<JsonElement>("/api/v1/workspace:query?query=Work", Token);
            Assert.Single(keyQuery.GetProperty("hits").EnumerateArray());

            using var writeBlocked = await keyClient.PostAsJsonAsync(
                $"{GamesPrefix}/games:addGame",
                new { title = "Should Fail" },
                Token
            );
            Assert.Equal(HttpStatusCode.Forbidden, writeBlocked.StatusCode);

            using var switchSpaceReq = new HttpRequestMessage(HttpMethod.Get, BootstrapPath);
            switchSpaceReq.Headers.Add(SpaceHeader, ResourceAccess.LocalSpace);
            using var switchSpaceResp = await keyClient.SendAsync(switchSpaceReq, Token);
            Assert.Equal(HttpStatusCode.Forbidden, switchSpaceResp.StatusCode);

            using var revokeResp = await adminClient.PostAsJsonAsync(
                "/api/v1/access:revokeAccessApiKey",
                new { keyId },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, revokeResp.StatusCode);

            using var afterRevoke = await keyClient.GetAsync(BootstrapPath, Token);
            Assert.Equal(HttpStatusCode.Unauthorized, afterRevoke.StatusCode);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task StrictIsolationBlocksSharingAndExplicitDenyInvalidatesMediaTickets()
    {
        using var workspace = new PluginWorkspace();
        using var cert = TestTls.CreateLocalCertificate();
        var (certPath, password) = await ExportCertAsync(workspace, cert);

        await using (
            var strictApp = ApplicationHost.Create([
                .. HttpsAuthArgs(workspace, certPath, password),
                $"--Access:AdminUser={Admin}",
                $"--Access:AdminPassword={password}",
                "--Access:PermissionProvider=strict-isolation",
            ])
        )
        {
            await strictApp.StartAsync(Token);
            try
            {
                using var adminClient = TestTls.CreateClient(new(strictApp.Urls.Single()), cert);
                var adminAccount = await SignInAsync(adminClient, Admin, password);
                var inspect = await adminClient.GetFromJsonAsync<JsonElement>(AccessInspectPath, Token);
                Assert.Equal("strict-isolation", inspect.GetProperty("permissionProviderId").GetString());
                Assert.False(inspect.TryGetProperty("supportsDirectGrants", out var supports) && supports.GetBoolean());

                using var addAlice = await adminClient.PostAsJsonAsync(
                    "/api/v1/access:addAccessUser",
                    new { username = Alice, password },
                    Token
                );
                Assert.Equal(HttpStatusCode.OK, addAlice.StatusCode);

                using var grantBlocked = await adminClient.PostAsJsonAsync(
                    ConfigureGrantPath,
                    new
                    {
                        username = Alice,
                        uri = ResourceUri.SpaceRoot(adminAccount),
                        mode = "read",
                    },
                    Token
                );
                Assert.Equal(HttpStatusCode.BadRequest, grantBlocked.StatusCode);
            }
            finally
            {
                await strictApp.StopAsync(CancellationToken.None);
            }
        }

        await using var directApp = ApplicationHost.Create([
            .. HttpsAuthArgs(workspace, certPath, password),
            $"--Access:AdminUser={Admin}",
            $"--Access:AdminPassword={password}",
        ]);
        await directApp.StartAsync(Token);
        try
        {
            var endpoint = new Uri(directApp.Urls.Single());
            using var adminClient = TestTls.CreateClient(endpoint, cert);
            var adminAccount = await SignInAsync(adminClient, Admin, password);

            var sampleDir = Path.Combine(workspace.DirectoryPath, "gallery-samples");
            Directory.CreateDirectory(sampleDir);
            await File.WriteAllBytesAsync(
                Path.Combine(sampleDir, "poster.png"),
                Convert.FromBase64String(OnePixelPngBase64),
                Token
            );

            using var scanResp = await adminClient.PostAsJsonAsync(
                $"{GalleryPrefix}/origins:scanGalleryOrigin",
                new
                {
                    scanner = "discover",
                    rootPath = sampleDir,
                    label = "Samples",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);

            await PostGrantAsync(adminClient, Alice, ResourceUri.SpaceRoot(adminAccount), "read");

            using var aliceClient = TestTls.CreateClient(endpoint, cert);
            _ = await SignInAsync(aliceClient, Alice, password);
            aliceClient.DefaultRequestHeaders.Add(SpaceHeader, adminAccount);

            var queried = await aliceClient.GetFromJsonAsync<JsonElement>(
                $"{GalleryPrefix}/items:query?scope=all",
                Token
            );
            var item = Assert.Single(queried.GetProperty("items").EnumerateArray());
            var itemId = item.GetProperty("id").GetString()!;
            var ticketUri = item.GetProperty("thumbnailUri").GetString()!;
            Assert.Contains("?ticket=", ticketUri, StringComparison.Ordinal);

            using var anonMediaClient = TestTls.CreateClient(endpoint, cert);
            using var okTicket = await anonMediaClient.GetAsync(ticketUri, Token);
            Assert.Equal(HttpStatusCode.OK, okTicket.StatusCode);

            await PostGrantAsync(
                adminClient,
                Alice,
                ResourceUri.PluginInSpace(GalleryPluginId, adminAccount),
                "read",
                denied: true
            );

            var afterDenyQuery = await aliceClient.GetFromJsonAsync<JsonElement>(
                $"{GalleryPrefix}/items:query?scope=all",
                Token
            );
            Assert.False(
                afterDenyQuery.TryGetProperty("items", out var deniedItems) && deniedItems.GetArrayLength() > 0
            );

            using var hiddenItem = await aliceClient.GetAsync($"{GalleryPrefix}/items/{itemId}:inspect", Token);
            Assert.Equal(HttpStatusCode.NotFound, hiddenItem.StatusCode);

            using var invalidatedTicket = await anonMediaClient.GetAsync(ticketUri, Token);
            Assert.Equal(HttpStatusCode.Forbidden, invalidatedTicket.StatusCode);
        }
        finally
        {
            await directApp.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task ColdStartPluginPermissionProviderGovernsAccessAndFailsClosedWhenMissingOrDisabled()
    {
        using var workspace = new PluginWorkspace();
        using var cert = TestTls.CreateLocalCertificate();
        var (certPath, password) = await ExportCertAsync(workspace, cert);

        Assert.Throws<OptionsValidationException>(() =>
            ApplicationHost.Create([
                .. HttpsAuthArgs(workspace, certPath, password),
                $"--Access:AdminUser={Admin}",
                $"--Access:AdminPassword={password}",
                "--Access:PermissionProvider=nonexistent-policy",
            ])
        );

        await StageCustomCompatibilityPluginAsync(workspace);
        string[] pluginPolicyArgs =
        [
            .. HttpsAuthArgs(workspace, certPath, password),
            $"--Access:AdminUser={Admin}",
            $"--Access:AdminPassword={password}",
            $"--Access:PermissionProvider={TestReadOnlyPermissionProvider.ProviderId}",
        ];

        await using (var app = ApplicationHost.Create(pluginPolicyArgs))
        {
            await app.StartAsync(Token);
            try
            {
                using var adminClient = TestTls.CreateClient(new(app.Urls.Single()), cert);
                _ = await SignInAsync(adminClient, Admin, password);

                var inspect = await adminClient.GetFromJsonAsync<JsonElement>(AccessInspectPath, Token);
                Assert.Equal(
                    TestReadOnlyPermissionProvider.ProviderId,
                    inspect.GetProperty("permissionProviderId").GetString()
                );

                using var readAllowed = await adminClient.GetAsync($"{CalendarPrefix}/calendars", Token);
                Assert.Equal(HttpStatusCode.OK, readAllowed.StatusCode);

                using var writeDenied = await adminClient.PostAsJsonAsync(
                    $"{CalendarPrefix}/calendars",
                    new { displayName = "Blocked By Plugin Policy", color = "#ef4444" },
                    Token
                );
                Assert.Equal(HttpStatusCode.Forbidden, writeDenied.StatusCode);

                app.Services.GetRequiredService<PluginRuntime>().SetEnabled(WebHostTests.CustomPluginId, false);
            }
            finally
            {
                await app.StopAsync(CancellationToken.None);
            }
        }

        Assert.Throws<OptionsValidationException>(() => ApplicationHost.Create(pluginPolicyArgs));
    }

    private static async Task<(string CertPath, string Password)> ExportCertAsync(
        PluginWorkspace workspace,
        X509Certificate2 cert
    )
    {
        var password = Guid.NewGuid().ToString("N");
        var certPath = Path.Combine(workspace.DirectoryPath, $"cert-{password}.pfx");
        await File.WriteAllBytesAsync(certPath, cert.Export(X509ContentType.Pkcs12, password), Token);
        return (certPath, password);
    }

    private static string[] HttpsAuthArgs(PluginWorkspace workspace, string certPath, string password) =>
        [
            "--Access:Enabled=true",
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
            "--Kestrel:Endpoints:Main:Url=https://127.0.0.1:0",
            $"--Kestrel:Endpoints:Main:Certificate:Path={certPath}",
            $"--Kestrel:Endpoints:Main:Certificate:Password={password}",
        ];

    private static async Task<string> SignInAsync(HttpClient client, string username, string password)
    {
        var auth = await new SessionHttpClient(client).AuthenticateUserAsync(
            new() { Username = username, Password = password },
            Token
        );
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return auth.Space;
    }

    private static async Task PostGrantAsync(
        HttpClient client,
        string subject,
        string uri,
        string mode,
        string subjectKind = "principal",
        bool denied = false
    )
    {
        using var resp = await client.PostAsJsonAsync(
            ConfigureGrantPath,
            new
            {
                username = subject,
                uri,
                mode,
                subjectKind,
                denied,
            },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    private static async Task StageCustomCompatibilityPluginAsync(PluginWorkspace workspace)
    {
        var testAssembly = typeof(WebHostTests.CustomRoutePlugin).Assembly.Location;
        var testAssemblyFile = Path.GetFileName(testAssembly);
        var pluginFolder = Path.Combine(workspace.Plugins, WebHostTests.CustomPluginId);
        Directory.CreateDirectory(pluginFolder);
        File.Copy(testAssembly, Path.Combine(pluginFolder, testAssemblyFile), overwrite: true);
        var selected = workspace
            .ReadPlugins()
            .Where(spec => spec.Id != GamesPluginId)
            .Select(spec => new PluginSelection(spec.Id, Path.GetFileName(spec.Assembly), spec.Required))
            .Append(new PluginSelection(WebHostTests.CustomPluginId, testAssemblyFile))
            .ToArray();
        await File.WriteAllTextAsync(
            Path.Combine(workspace.Plugins, "plugins.json"),
            JsonSerializer.Serialize(selected, WorkflowJson.Options),
            Token
        );
    }
}
