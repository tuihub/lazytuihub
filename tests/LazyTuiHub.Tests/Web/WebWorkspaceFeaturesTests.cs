using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using LazyTuiHub.Client;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class WebWorkspaceFeaturesTests
{
    private const string Admin = "admin";
    private const string Alice = "alice";
    private const string SpaceHeader = "X-LazyTuiHub-Space";
    private const string GamesPrefix = "/api/plugins/lazytuihub.plugin.tuihub.games/v1";
    private const string RssPrefix = "/api/plugins/lazytuihub.plugin.tuihub.rss/v1";
    private const string CalendarPrefix = "/api/plugins/lazytuihub.plugin.tuihub.calendar/v1";
    private const string AccessInspectPath = "/api/v1/access:inspect";
    private const string AddAccessUserPath = "/api/v1/access:addAccessUser";
    private const string ConfigureAccessGrantPath = "/api/v1/access:configureAccessGrant";
    private const string ArticlesPluginId = "lazytuihub.plugin.tuihub.articles";
    private const string RssPluginId = "lazytuihub.plugin.tuihub.rss";
    private const string GamesPluginId = "lazytuihub.plugin.tuihub.games";
    private const string CalendarPluginId = "lazytuihub.plugin.tuihub.calendar";
    private const string NebulaFeedXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <rss version="2.0">
          <channel>
            <title>Nebula News Feed</title>
            <link>https://example.test/nebula</link>
            <description>Deep space dispatches</description>
            <item>
              <guid>nebula-chronicle-1</guid>
              <title>Nebula Chronicle</title>
              <link>https://example.test/nebula/1</link>
              <description>Exploring the outer rim of the workspace.</description>
            </item>
          </channel>
        </rss>
        """;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WorkspaceSearchWorkflowTracesAndBoundaryInputsWorkEndToEnd()
    {
        using var workspace = new PluginWorkspace();
        await using var feedFixture = await StartFeedFixtureAsync();
        await using var app = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
        ]);
        RegisterEchoWorkflow(app.Services.GetRequiredService<WorkflowRuntime>());

        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };
            var feedName = await SeedWorkspaceItemsAsync(http, feedFixture.Urls.Single());
            await VerifyCapabilityWorkflowTracesAsync(http, feedName);
            await VerifyCrossPluginSearchAsync(http);
            await VerifyBoundaryInputExecutionAsync(http);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
            await feedFixture.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task AccessManagementEndpointsEnforceBoundariesAndIsolateWorkspaceSearch()
    {
        using var workspace = new PluginWorkspace();
        using var certificate = TestTls.CreateLocalCertificate();
        var certFile = Path.Combine(workspace.DirectoryPath, "access-loopback.pfx");
        var password = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(certFile, certificate.Export(X509ContentType.Pkcs12, password), Token);

        await using var app = ApplicationHost.Create([
            "--Access:Enabled=true",
            $"--Access:AdminUser={Admin}",
            $"--Access:AdminPassword={password}",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
            "--Kestrel:Endpoints:Main:Url=https://127.0.0.1:0",
            $"--Kestrel:Endpoints:Main:Certificate:Path={certFile}",
            $"--Kestrel:Endpoints:Main:Certificate:Password={password}",
        ]);
        await app.StartAsync(Token);
        try
        {
            var endpoint = new Uri(app.Urls.Single());
            using var adminClient = TestTls.CreateClient(endpoint, certificate);
            var adminAccount = await AuthenticateAsync(adminClient, Admin, password);

            await VerifyAdminUserAndDeviceManagementAsync(adminClient, password);
            using var addGame = await adminClient.PostAsJsonAsync(
                $"{GamesPrefix}/games:addGame",
                new { title = "Secret Admin Game" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addGame.StatusCode);

            using var aliceClient = TestTls.CreateClient(endpoint, certificate);
            _ = await AuthenticateAsync(aliceClient, Alice, password);
            await VerifyNonAdminDeviceGrantsAsync(aliceClient);
            await VerifyScopedSseAndPausedTasksAsync(adminClient, aliceClient);

            aliceClient.DefaultRequestHeaders.Add(SpaceHeader, adminAccount);
            var hiddenSearch = await aliceClient.GetFromJsonAsync<JsonElement>(
                "/api/v1/workspace:query?query=Secret",
                Token
            );
            Assert.False(hiddenSearch.TryGetProperty("hits", out var hiddenHits) && hiddenHits.GetArrayLength() > 0);

            var gamesUri = ResourceUri.InSpace(GamesPluginId, adminAccount, "games");
            using var grantResp = await adminClient.PostAsJsonAsync(
                ConfigureAccessGrantPath,
                new
                {
                    username = Alice,
                    uri = gamesUri,
                    mode = "read",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, grantResp.StatusCode);

            var adminInspect = await adminClient.GetFromJsonAsync<JsonElement>(AccessInspectPath, Token);
            Assert.Contains(adminInspect.GetProperty("issuedGrants").EnumerateArray(), grant =>
                grant.GetProperty("username").GetString() == Alice
                && grant.GetProperty("uri").GetString() == gamesUri
                && grant.GetProperty("canRead").GetBoolean()
            );

            var visibleSearch = await aliceClient.GetFromJsonAsync<JsonElement>(
                "/api/v1/workspace:query?query=Secret",
                Token
            );
            var hit = Assert.Single(visibleSearch.GetProperty("hits").EnumerateArray());
            Assert.Equal(GamesPluginId, hit.GetProperty("pluginId").GetString());
            Assert.Equal("Secret Admin Game", hit.GetProperty("title").GetString());
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    private static async Task<WebApplication> StartFeedFixtureAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var fixture = builder.Build();
        fixture.MapGet("/nebula.xml", () => Results.Text(NebulaFeedXml, "application/rss+xml"));
        await fixture.StartAsync(Token);
        return fixture;
    }

    private static void RegisterEchoWorkflow(WorkflowRuntime runtime)
    {
        StreamNodes.Transform<string, string>(runtime.Registry.Registration, "test.upper", "test", (packet, _, _) =>
            AsyncEnumerableOf(new DataPacket<string>(packet.Value.ToUpperInvariant(), packet.Reference))
        );
        runtime.Register(
            new PipelineDefinition(
                "test.echo",
                [PipelineNode.Create("echo", "test.upper")],
                [],
                Inputs: [new("echo", StreamNodes.Input)],
                Outputs: [new("echo", StreamNodes.Output)]
            )
        );
    }

    private static async IAsyncEnumerable<T> AsyncEnumerableOf<T>(T value)
    {
        await Task.Yield();
        yield return value;
    }

    private static async Task<string> SeedWorkspaceItemsAsync(HttpClient http, string fixtureBaseUrl)
    {
        using var gameResp = await http.PostAsJsonAsync(
            $"{GamesPrefix}/games:addGame",
            new { title = "Nebula Odyssey" },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, gameResp.StatusCode);

        using var calResp = await http.PostAsJsonAsync(
            $"{CalendarPrefix}/calendars",
            new
            {
                displayName = "Nebula Plans",
                color = "#2563eb",
                timeZone = "UTC",
                visible = true,
            },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, calResp.StatusCode);
        var calendarName = (await calResp.Content.ReadFromJsonAsync<JsonElement>(Token))
            .GetProperty("name")
            .GetString()!;

        using var eventResp = await http.PostAsJsonAsync(
            $"{CalendarPrefix}/{calendarName}/events",
            new
            {
                summary = "Nebula Launch Party",
                allDay = true,
                startDate = new
                {
                    year = 2026,
                    month = 12,
                    day = 20,
                },
                endDate = new
                {
                    year = 2026,
                    month = 12,
                    day = 21,
                },
            },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, eventResp.StatusCode);

        using var feedResp = await http.PostAsJsonAsync(
            $"{RssPrefix}/feeds",
            new { uri = $"{fixtureBaseUrl}/nebula.xml", displayName = "Nebula News Feed" },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, feedResp.StatusCode);
        return (await feedResp.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("name").GetString()!;
    }

    private static async Task VerifyCapabilityWorkflowTracesAsync(HttpClient http, string feedName)
    {
        using var pluginsResp = await http.PostAsJsonAsync(
            "/api/v1/capabilities:invokeCapability",
            new { group = "plugins", action = "list" },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, pluginsResp.StatusCode);
        var pluginsResult = await pluginsResp.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.True(pluginsResult.GetProperty("ok").GetBoolean());
        Assert.False(
            pluginsResult.TryGetProperty("workflowTraces", out var pluginTraces) && pluginTraces.GetArrayLength() > 0
        );

        using var refreshResp = await http.PostAsJsonAsync(
            "/api/v1/capabilities:invokeCapability",
            new
            {
                group = "rss",
                action = "refresh",
                argumentsJson = new Dictionary<string, string> { ["name"] = JsonSerializer.Serialize(feedName) },
            },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
        var refreshResult = await refreshResp.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.True(refreshResult.GetProperty("ok").GetBoolean());
        var trace = Assert.Single(refreshResult.GetProperty("workflowTraces").EnumerateArray());
        Assert.Equal("rss.ingest", trace.GetProperty("workflow").GetString());
        Assert.NotEmpty(trace.GetProperty("overview").GetProperty("plan").GetProperty("nodes").EnumerateArray());
        Assert.Contains(trace.GetProperty("progress").EnumerateArray(), step =>
            step.GetProperty("nodeId").GetString() == "store"
        );
    }

    private static async Task VerifyCrossPluginSearchAsync(HttpClient http)
    {
        var search = await http.GetFromJsonAsync<JsonElement>(
            "/api/v1/workspace:query?query=Nebula&limitPerPlugin=5",
            Token
        );
        var hits = search.GetProperty("hits").EnumerateArray().ToArray();

        var articleHit = Assert.Single(hits, item =>
            item.GetProperty("pluginId").GetString() == ArticlesPluginId
            && item.GetProperty("category").GetString() == "article"
        );
        Assert.Equal("Nebula Chronicle", articleHit.GetProperty("title").GetString());
        Assert.StartsWith(
            $"/plugins/{ArticlesPluginId}/reader/all/articles/",
            articleHit.GetProperty("targetPath").GetString(),
            StringComparison.Ordinal
        );

        var feedHit = Assert.Single(hits, item =>
            item.GetProperty("pluginId").GetString() == RssPluginId
            && item.GetProperty("category").GetString() == "feed"
        );
        Assert.Equal("Nebula News Feed", feedHit.GetProperty("title").GetString());
        Assert.StartsWith(
            $"/plugins/{ArticlesPluginId}/reader/feeds/",
            feedHit.GetProperty("targetPath").GetString(),
            StringComparison.Ordinal
        );

        var gameHit = Assert.Single(hits, item =>
            item.GetProperty("pluginId").GetString() == GamesPluginId
            && item.GetProperty("category").GetString() == "game"
        );
        Assert.Equal("Nebula Odyssey", gameHit.GetProperty("title").GetString());
        Assert.StartsWith(
            $"/plugins/{GamesPluginId}/games/all?game=",
            gameHit.GetProperty("targetPath").GetString(),
            StringComparison.Ordinal
        );

        var eventHit = Assert.Single(hits, item =>
            item.GetProperty("pluginId").GetString() == CalendarPluginId
            && item.GetProperty("category").GetString() == "event"
        );
        Assert.Equal("Nebula Launch Party", eventHit.GetProperty("title").GetString());
        var eventPath = eventHit.GetProperty("targetPath").GetString()!;
        Assert.StartsWith($"/plugins/{CalendarPluginId}/calendar?event=", eventPath, StringComparison.Ordinal);
        Assert.Contains("date=2026-12-20", eventPath, StringComparison.Ordinal);
        Assert.StartsWith(
            "lazytuihub://local/tuihub.calendar/calendars/",
            eventHit.GetProperty("resourceUri").GetString(),
            StringComparison.Ordinal
        );

        Assert.Contains(hits, item =>
            item.GetProperty("pluginId").GetString() == CalendarPluginId
            && item.GetProperty("category").GetString() == "calendar"
            && item.GetProperty("title").GetString() == "Nebula Plans"
        );
    }

    private static async Task VerifyBoundaryInputExecutionAsync(HttpClient http)
    {
        using var execResp = await http.PostAsJsonAsync(
            "/api/v1/workflows/test.echo:executeWorkflow",
            new
            {
                boundaryInputs = new[]
                {
                    new
                    {
                        node = "echo",
                        port = StreamNodes.Input,
                        payloadsJson = new[] { "\"hello-boundary\"" },
                    },
                },
            },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, execResp.StatusCode);
        var execJson = await execResp.Content.ReadFromJsonAsync<JsonElement>(Token);
        var output = Assert.Single(execJson.GetProperty("outputs").EnumerateArray());
        Assert.Equal(
            "HELLO-BOUNDARY",
            JsonSerializer.Deserialize<string>(output.GetProperty("payloadJson").GetString()!)
        );
        Assert.Contains(execJson.GetProperty("progress").EnumerateArray(), step =>
            step.GetProperty("nodeId").GetString() == "echo"
        );
    }

    private static async Task<string> AuthenticateAsync(HttpClient client, string username, string password)
    {
        var auth = await new SessionHttpClient(client).AuthenticateUserAsync(
            new() { Username = username, Password = password },
            Token
        );
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return auth.Space;
    }

    private static async Task VerifyAdminUserAndDeviceManagementAsync(HttpClient adminClient, string password)
    {
        var inspect = await adminClient.GetFromJsonAsync<JsonElement>(AccessInspectPath, Token);
        Assert.True(inspect.GetProperty("accessEnabled").GetBoolean());
        Assert.True(inspect.GetProperty("canManageUsers").GetBoolean());
        Assert.True(inspect.GetProperty("canManageDevices").GetBoolean());
        Assert.True(inspect.GetProperty("canManageSpaceGrants").GetBoolean());
        Assert.Contains(inspect.GetProperty("users").EnumerateArray(), user =>
            user.GetProperty("username").GetString() == Admin
        );

        using var addAlice = await adminClient.PostAsJsonAsync(
            AddAccessUserPath,
            new { username = Alice, password },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, addAlice.StatusCode);
        var created = await addAlice.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal(Alice, created.GetProperty("user").GetProperty("username").GetString());

        using var duplicateAlice = await adminClient.PostAsJsonAsync(
            AddAccessUserPath,
            new { username = Alice, password },
            Token
        );
        Assert.True(
            duplicateAlice.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.PreconditionFailed,
            $"Expected 400 or 412 for duplicate username, got {duplicateAlice.StatusCode}"
        );

        using var assignDevice = await adminClient.PostAsJsonAsync(
            "/api/v1/access:assignDeviceOwner",
            new { device = "worker-1", username = Alice },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, assignDevice.StatusCode);
        var assigned = await assignDevice.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal(Alice, assigned.GetProperty("device").GetProperty("ownerUsername").GetString());
    }

    private static async Task VerifyNonAdminDeviceGrantsAsync(HttpClient aliceClient)
    {
        var inspect = await aliceClient.GetFromJsonAsync<JsonElement>(AccessInspectPath, Token);
        Assert.False(inspect.TryGetProperty("canManageUsers", out var manageUsers) && manageUsers.GetBoolean());
        Assert.False(inspect.TryGetProperty("canManageDevices", out var manageDevices) && manageDevices.GetBoolean());
        Assert.True(inspect.GetProperty("canManageSpaceGrants").GetBoolean());
        Assert.Contains(inspect.GetProperty("ownedDevices").EnumerateArray(), device =>
            device.GetString() == "worker-1"
        );
        Assert.False(inspect.TryGetProperty("users", out var users) && users.GetArrayLength() > 0);

        using var forbiddenAdd = await aliceClient.PostAsJsonAsync(
            AddAccessUserPath,
            new { username = "bob", password = "secret-password" },
            Token
        );
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAdd.StatusCode);

        const string deviceJobsUri = "lazytuihub://core/devices/worker-1/jobs";
        using var grantResp = await aliceClient.PostAsJsonAsync(
            ConfigureAccessGrantPath,
            new
            {
                username = Admin,
                uri = deviceJobsUri,
                mode = "write",
            },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, grantResp.StatusCode);

        var afterGrant = await aliceClient.GetFromJsonAsync<JsonElement>(AccessInspectPath, Token);
        Assert.Contains(afterGrant.GetProperty("issuedGrants").EnumerateArray(), grant =>
            grant.GetProperty("username").GetString() == Admin
            && grant.GetProperty("uri").GetString() == deviceJobsUri
            && grant.GetProperty("canWrite").GetBoolean()
        );

        using var revokeResp = await aliceClient.PostAsJsonAsync(
            ConfigureAccessGrantPath,
            new
            {
                username = Admin,
                uri = deviceJobsUri,
                mode = "none",
            },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, revokeResp.StatusCode);

        var afterRevoke = await aliceClient.GetFromJsonAsync<JsonElement>(AccessInspectPath, Token);
        Assert.False(
            afterRevoke.TryGetProperty("issuedGrants", out var remainingGrants)
                && remainingGrants.EnumerateArray().Any(grant => grant.GetProperty("uri").GetString() == deviceJobsUri)
        );
    }

    private static async Task VerifyScopedSseAndPausedTasksAsync(HttpClient adminClient, HttpClient aliceClient)
    {
        var catalog = await adminClient.GetFromJsonAsync<JsonElement>("/api/v1/plugins:inspectPluginCatalog", Token);
        var tasks = catalog.GetProperty("tasks").EnumerateArray().ToArray();
        Assert.NotEmpty(tasks);
        Assert.All(tasks, task => Assert.Equal("paused", task.GetProperty("state").GetString()));

        var workflowCatalog = await adminClient.GetFromJsonAsync<JsonElement>(
            "/api/v1/workflows:inspectWorkflowCatalog",
            Token
        );
        Assert.NotEmpty(workflowCatalog.GetProperty("workflows").EnumerateArray());

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Token);
        cts.CancelAfter(TimeSpan.FromSeconds(10));

        using var adminStreamResp = await adminClient.GetAsync(
            "/api/v1/events",
            HttpCompletionOption.ResponseHeadersRead,
            cts.Token
        );
        using var aliceStreamResp = await aliceClient.GetAsync(
            "/api/v1/events",
            HttpCompletionOption.ResponseHeadersRead,
            cts.Token
        );
        Assert.Equal(HttpStatusCode.OK, adminStreamResp.StatusCode);
        Assert.Equal(HttpStatusCode.OK, aliceStreamResp.StatusCode);

        await using var adminStream = await adminStreamResp.Content.ReadAsStreamAsync(cts.Token);
        await using var aliceStream = await aliceStreamResp.Content.ReadAsStreamAsync(cts.Token);
        using var adminReader = new StreamReader(adminStream);
        using var aliceReader = new StreamReader(aliceStream);

        Assert.Equal(": connected", await adminReader.ReadLineAsync(cts.Token));
        _ = await adminReader.ReadLineAsync(cts.Token);
        Assert.Equal(": connected", await aliceReader.ReadLineAsync(cts.Token));
        _ = await aliceReader.ReadLineAsync(cts.Token);

        using var addPrivateGame = await adminClient.PostAsJsonAsync(
            $"{GamesPrefix}/games:addGame",
            new { title = "Private Admin Event Game" },
            cts.Token
        );
        Assert.Equal(HttpStatusCode.OK, addPrivateGame.StatusCode);

        using var adminGameEvent = await ReadNextSseEventAsync(adminReader, cts.Token);
        Assert.Equal(GamesPluginId, adminGameEvent.RootElement.GetProperty("pluginId").GetString());
        Assert.Equal("games.changed", adminGameEvent.RootElement.GetProperty("type").GetString());

        using var addBob = await adminClient.PostAsJsonAsync(
            AddAccessUserPath,
            new { username = "bob", password = "bob-password-123" },
            cts.Token
        );
        Assert.Equal(HttpStatusCode.OK, addBob.StatusCode);

        using var adminAccessEvent = await ReadNextSseEventAsync(adminReader, cts.Token);
        Assert.Equal("host", adminAccessEvent.RootElement.GetProperty("pluginId").GetString());
        Assert.Equal("access.changed", adminAccessEvent.RootElement.GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, adminAccessEvent.RootElement.GetProperty("payload").ValueKind);

        using var aliceFirstEvent = await ReadNextSseEventAsync(aliceReader, cts.Token);
        Assert.Equal("host", aliceFirstEvent.RootElement.GetProperty("pluginId").GetString());
        Assert.Equal("access.changed", aliceFirstEvent.RootElement.GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, aliceFirstEvent.RootElement.GetProperty("payload").ValueKind);
    }

    private static async Task<JsonDocument> ReadNextSseEventAsync(StreamReader reader, CancellationToken token)
    {
        while (true)
        {
            var line = await reader.ReadLineAsync(token);
            Assert.NotNull(line);
            if (line.StartsWith("data: ", StringComparison.Ordinal))
                return JsonDocument.Parse(line["data: ".Length..]);
        }
    }
}
