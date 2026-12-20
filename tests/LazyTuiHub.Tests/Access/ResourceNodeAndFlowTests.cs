using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using LazyTuiHub.Client;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class ResourceNodeAndFlowTests
{
    private const string Admin = "admin";
    private const string Member = "alice";
    private const string SpaceHeader = "X-LazyTuiHub-Space";
    private const string ArticlesPluginId = "lazytuihub.plugin.tuihub.articles";
    private const string GamesPluginId = "lazytuihub.plugin.tuihub.games";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void ResourceNodeEnforcesSingleTreeReadOnlyParentDynamicSpaceAndNestedReadScope()
    {
        var access = new ResourceAccess(singleSpace: false);
        var spaceRoot = ResourceNode.CreateSpacePluginRoot("lazytuihub.plugin.acme.notes", access);
        var globalRoot = ResourceNode.CreateGlobalPluginRoot("lazytuihub.plugin.acme.notes", access);

        var notebooks = spaceRoot.Child("notebooks");
        var note = notebooks.Child("nb-1", "notes", "n-2");
        var globalConfig = globalRoot.Child("config", "sync");

        // Parent is strictly read-only: callers holding a child handle cannot downcast to escape.
        Assert.NotNull(note.Parent);
        Assert.Null(note.Parent as ResourceNode);
        Assert.Equal("notes", note.Parent!.Segment);
        Assert.Equal("nb-1", note.Parent.Parent!.Segment);
        Assert.Equal("notebooks", note.Parent.Parent.Parent!.Segment);
        Assert.Equal("acme.notes", note.Parent.Parent.Parent.Parent!.Segment);

        // Global node is space-independent.
        Assert.Equal("lazytuihub://core/plugins/acme.notes/config/sync", globalConfig.ResolveUri());
        Assert.Equal("lazytuihub://core/plugins/acme.notes/config/sync", globalConfig.ResolveUri("family"));

        // Space node resolves lazily against the active principal space and supports arbitrary nested ReadScope.
        using (
            access.Enter(
                new("u1", "family", () =>
                    [
                        new("lazytuihub://family/acme.notes/notebooks/nb-1/notes", AccessMode.Read),
                        new(
                            "lazytuihub://family/acme.notes/notebooks/nb-1/notes/secret",
                            AccessMode.None,
                            AccessMode.Read
                        ),
                    ]
                )
            )
        )
        {
            Assert.Equal("family", note.CurrentSpace);
            Assert.Equal("lazytuihub://family/acme.notes/notebooks/nb-1/notes/n-2", note.ResolveUri());
            Assert.True(note.Allows(AccessMode.Read));
            Assert.False(note.Allows(AccessMode.Write));
            Assert.Throws<AccessDeniedException>(() => note.Require(AccessMode.Write));

            var nestedNotes = notebooks.Child("nb-1", "notes");
            var scope = nestedNotes.ReadScope();
            Assert.True(scope.AllowsChild("n-2"));
            Assert.False(scope.AllowsChild("secret"));
            Assert.Equal(["secret"], scope.ExcludedIds!);
        }
    }

    [Fact]
    public async Task AuthorizationFlowSupportsPendingApprovalDenyCancelAndFilesystemAndPageAccess()
    {
        using var workspace = new PluginWorkspace();
        using var cert = TestTls.CreateLocalCertificate();
        var certPath = Path.Combine(workspace.DirectoryPath, "loopback.pfx");
        var password = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(certPath, cert.Export(X509ContentType.Pkcs12, password), Token);

        await using var app = ApplicationHost.Create([
            "--urls=https://127.0.0.1:0",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
            $"--Kestrel:Certificates:Default:Path={certPath}",
            $"--Kestrel:Certificates:Default:Password={password}",
            "--Access:Enabled=true",
            $"--Access:AdminUser={Admin}",
            $"--Access:AdminPassword={password}",
        ]);
        await app.StartAsync(Token);
        try
        {
            var endpoint = new Uri(app.Urls.Single());
            using var adminClient = TestTls.CreateClient(endpoint, cert);
            var adminAuth = await new SessionHttpClient(adminClient).AuthenticateUserAsync(
                new() { Username = Admin, Password = password },
                Token
            );
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.Token);

            using var addUser = await adminClient.PostAsJsonAsync(
                "/api/v1/access:addAccessUser",
                new { username = Member, password },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addUser.StatusCode);

            using var memberClient = TestTls.CreateClient(endpoint, cert);
            var memberAuth = await new SessionHttpClient(memberClient).AuthenticateUserAsync(
                new() { Username = Member, Password = password },
                Token
            );
            memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                memberAuth.Token
            );

            // 1. Member starts without host filesystem browse access and initiates an async flow.
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await memberClient.GetAsync("/api/v1/filesystem:browse", Token)).StatusCode
            );

            using var initiateFs = await memberClient.PostAsJsonAsync(
                "/api/v1/authorizations:initiateAuthorizationFlow",
                new
                {
                    resourceUri = "lazytuihub://core/system/filesystem",
                    mode = "read",
                    reason = "Import local media folder",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, initiateFs.StatusCode);
            var fsFlow = (await initiateFs.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("flow");
            var fsFlowId = fsFlow.GetProperty("flowId").GetString()!;
            Assert.Equal("pending", fsFlow.GetProperty("status").GetString());

            // Member cannot self-approve their own pending flow.
            using var selfApprove = await memberClient.PostAsJsonAsync(
                "/api/v1/authorizations:resolveAuthorizationFlow",
                new { flowId = fsFlowId, action = "approve" },
                Token
            );
            Assert.Equal(HttpStatusCode.Forbidden, selfApprove.StatusCode);

            // Admin sees pending flow in approver queue and approves it.
            var approverPending = await adminClient.GetFromJsonAsync<JsonElement>(
                "/api/v1/authorizations:queryAuthorizationFlows?approverPendingOnly=true",
                Token
            );
            Assert.Contains(approverPending.GetProperty("flows").EnumerateArray(), item =>
                item.GetProperty("flowId").GetString() == fsFlowId
            );

            using var approveFs = await adminClient.PostAsJsonAsync(
                "/api/v1/authorizations:resolveAuthorizationFlow",
                new
                {
                    flowId = fsFlowId,
                    action = "approve",
                    note = "Approved for import",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, approveFs.StatusCode);
            var approvedFs = (await approveFs.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("flow");
            Assert.Equal("approved", approvedFs.GetProperty("status").GetString());
            Assert.Equal(Admin, approvedFs.GetProperty("resolver").GetString());

            // Member immediately has access to browse host filesystem.
            Assert.Equal(
                HttpStatusCode.OK,
                (await memberClient.GetAsync("/api/v1/filesystem:browse", Token)).StatusCode
            );

            // 2. Framework-managed page node (//{space}/core/pages/<pluginKey>/<pageId>) follows the exact same flow.
            var adminArticlesPageUri = ResourceUri.SpacePage(adminAuth.Space, ArticlesPluginId, "reader");
            memberClient.DefaultRequestHeaders.Add(SpaceHeader, adminAuth.Space);
            var beforePageBootstrap = await memberClient.GetFromJsonAsync<JsonElement>(
                "/api/v1/workspace:bootstrap",
                Token
            );
            Assert.False(
                beforePageBootstrap.TryGetProperty("pages", out var beforePages) && beforePages.GetArrayLength() > 0
            );

            using var initiatePage = await memberClient.PostAsJsonAsync(
                "/api/v1/authorizations:initiateAuthorizationFlow",
                new
                {
                    resourceUri = adminArticlesPageUri,
                    mode = "read",
                    reason = "View shared articles",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, initiatePage.StatusCode);
            var pageFlowId = (await initiatePage.Content.ReadFromJsonAsync<JsonElement>(Token))
                .GetProperty("flow")
                .GetProperty("flowId")
                .GetString()!;

            // Admin approves page flow -> member now sees Articles reader page in admin's space.
            using var approvePage = await adminClient.PostAsJsonAsync(
                "/api/v1/authorizations:resolveAuthorizationFlow",
                new { flowId = pageFlowId, action = "approve" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, approvePage.StatusCode);

            var afterPageBootstrap = await memberClient.GetFromJsonAsync<JsonElement>(
                "/api/v1/workspace:bootstrap",
                Token
            );
            var visiblePage = Assert.Single(afterPageBootstrap.GetProperty("pages").EnumerateArray());
            Assert.Equal(ArticlesPluginId, visiblePage.GetProperty("pluginId").GetString());
            Assert.Equal("reader", visiblePage.GetProperty("id").GetString());

            // 3. Requester can cancel their own pending flow.
            using var cancelCandidate = await memberClient.PostAsJsonAsync(
                "/api/v1/authorizations:initiateAuthorizationFlow",
                new { resourceUri = ResourceUri.InSpace(GamesPluginId, adminAuth.Space, "games"), mode = "write" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, cancelCandidate.StatusCode);
            var cancelFlowId = (await cancelCandidate.Content.ReadFromJsonAsync<JsonElement>(Token))
                .GetProperty("flow")
                .GetProperty("flowId")
                .GetString()!;

            using var cancelResp = await memberClient.PostAsJsonAsync(
                "/api/v1/authorizations:resolveAuthorizationFlow",
                new
                {
                    flowId = cancelFlowId,
                    action = "cancel",
                    note = "No longer needed",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
            Assert.Equal(
                "cancelled",
                (await cancelResp.Content.ReadFromJsonAsync<JsonElement>(Token))
                    .GetProperty("flow")
                    .GetProperty("status")
                    .GetString()
            );

            // 4. Manager initiating a grant directly is approved immediately.
            using var immediateGrant = await adminClient.PostAsJsonAsync(
                "/api/v1/authorizations:initiateAuthorizationFlow",
                new
                {
                    resourceUri = ResourceUri.InSpace(ArticlesPluginId, adminAuth.Space, "articles"),
                    mode = "read",
                    targetSubject = Member,
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, immediateGrant.StatusCode);
            Assert.Equal(
                "approved",
                (await immediateGrant.Content.ReadFromJsonAsync<JsonElement>(Token))
                    .GetProperty("flow")
                    .GetProperty("status")
                    .GetString()
            );
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task ColdPathReflectionDebugInspectorAndCompiledTrieResolvePluginNodesAndPages()
    {
        using var workspace = new PluginWorkspace();
        await using var app = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
        ]);
        await app.StartAsync(Token);
        try
        {
            var runtime = app.Services.GetRequiredService<PluginRuntime>();

            // O(1) bijection for framework-managed space page nodes.
            Assert.True(
                runtime.TryResolveResourceLink(
                    "lazytuihub://local/core/pages/tuihub.games/games",
                    out _,
                    out var pageView
                )
            );
            Assert.Equal($"/plugins/{GamesPluginId}/games", pageView);

            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };
            var targetUri = "lazytuihub://local/tuihub.articles/articles/art-99";
            var inspected = await http.GetFromJsonAsync<JsonElement>(
                $"/api/v1/resources:inspectResource?uri={Uri.EscapeDataString(targetUri)}",
                Token
            );

            Assert.Equal(targetUri, inspected.GetProperty("canonicalUri").GetString());
            Assert.Equal("space", inspected.GetProperty("scope").GetString());
            Assert.Equal(ArticlesPluginId, inspected.GetProperty("ownerPluginId").GetString());
            Assert.Equal("all", inspected.GetProperty("effectiveMode").GetString());
            Assert.Equal(
                $"/plugins/{ArticlesPluginId}/reader/all/articles/art-99",
                inspected.GetProperty("resolvedViewPath").GetString()
            );

            var matched = inspected.GetProperty("matchedNode");
            Assert.Equal("tuihub.articles/articles", matched.GetProperty("templatePath").GetString());
            Assert.Equal(ArticlesPluginId, matched.GetProperty("ownerPluginId").GetString());
            Assert.Equal(
                ["art-99"],
                inspected.GetProperty("remainingSegments").EnumerateArray().Select(e => e.GetString()!)
            );
            Assert.Contains(
                inspected.GetProperty("relatedCapabilityGroups").EnumerateArray().Select(e => e.GetString()!),
                group => group == "articles"
            );
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task MinimalApiPluginEndpointsMapAccessDeniedTo403InsteadOf500()
    {
        using var workspace = new PluginWorkspace();
        using var cert = TestTls.CreateLocalCertificate();
        var certPath = Path.Combine(workspace.DirectoryPath, "loopback.pfx");
        var password = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(certPath, cert.Export(X509ContentType.Pkcs12, password), Token);

        var testAssembly = typeof(WebHostTests.CustomRoutePlugin).Assembly.Location;
        var testAssemblyFile = Path.GetFileName(testAssembly);
        var pluginDir = Path.Combine(workspace.Plugins, WebHostTests.CustomPluginId);
        Directory.CreateDirectory(pluginDir);
        File.Copy(testAssembly, Path.Combine(pluginDir, testAssemblyFile));
        var selected = workspace
            .ReadPlugins()
            .Where(spec => spec.Id != GamesPluginId)
            .Select(spec => new PluginSelection(spec.Id, Path.GetFileName(spec.Assembly), spec.Required))
            .Append(new PluginSelection(WebHostTests.CustomPluginId, testAssemblyFile))
            .ToArray();
        await File.WriteAllTextAsync(
            Path.Combine(workspace.Plugins, PluginManifest.FileName),
            PluginManifest.Format(selected),
            Token
        );

        await using var app = ApplicationHost.Create([
            "--urls=https://127.0.0.1:0",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
            $"--Kestrel:Certificates:Default:Path={certPath}",
            $"--Kestrel:Certificates:Default:Password={password}",
            "--Access:Enabled=true",
            $"--Access:AdminUser={Admin}",
            $"--Access:AdminPassword={password}",
        ]);
        await app.StartAsync(Token);
        try
        {
            var endpoint = new Uri(app.Urls.Single());
            using var adminClient = TestTls.CreateClient(endpoint, cert);
            var adminAuth = await new SessionHttpClient(adminClient).AuthenticateUserAsync(
                new() { Username = Admin, Password = password },
                Token
            );
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.Token);

            using var addUser = await adminClient.PostAsJsonAsync(
                "/api/v1/access:addAccessUser",
                new { username = Member, password },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addUser.StatusCode);

            using var memberClient = TestTls.CreateClient(endpoint, cert);
            var memberAuth = await new SessionHttpClient(memberClient).AuthenticateUserAsync(
                new() { Username = Member, Password = password },
                Token
            );
            memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                memberAuth.Token
            );
            memberClient.DefaultRequestHeaders.Add(SpaceHeader, adminAuth.Space);

            // Direct ResourceNode.Require(Write) inside a Minimal API endpoint maps cleanly to 403 Forbidden.
            using var forbidden = await memberClient.PostAsync(
                $"/api/plugins/{WebHostTests.CustomPluginId}/protected-items/item-1",
                content: null,
                Token
            );
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

            // Admin in own space succeeds with 200 OK.
            using var allowed = await adminClient.PostAsync(
                $"/api/plugins/{WebHostTests.CustomPluginId}/protected-items/item-1",
                content: null,
                Token
            );
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }
}
