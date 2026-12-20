using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using LazyTuiHub.Client;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class NotesExampleTests
{
    private const string NotesPluginId = "lazytuihub.plugin.examples.notes";
    private const string NotesAssembly = "LazyTuiHub.Plugin.Examples.Notes.dll";
    private const string NotesPrefix = "/api/plugins/lazytuihub.plugin.examples.notes";
    private const string SpaceHeader = "X-LazyTuiHub-Space";
    private const string AdminUser = "admin";
    private const string ReaderUser = "alice";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task NotesPluginPersistsInSqliteServesWebBundleAndSupportsCapabilities()
    {
        using var workspace = new PluginWorkspace();
        await StageNotesPluginAsync(workspace);

        await using var app = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
        ]);
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };

            // Embedded web bundle is served under the plugin's static asset route.
            using var webAsset = await http.GetAsync($"/plugins/{NotesPluginId}/assets/index.js", Token);
            Assert.Equal(HttpStatusCode.OK, webAsset.StatusCode);
            var js = await webAsset.Content.ReadAsStringAsync(Token);
            Assert.Contains("mount", js, StringComparison.Ordinal);

            // HTTP CRUD persists notes in the plugin's isolated SQLite database.
            using var createResp = await http.PostAsJsonAsync(
                $"{NotesPrefix}/notes",
                new { title = "First note", body = "Stored in SQLite" },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
            var created = await createResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            var createdId = created.GetProperty("id").GetString()!;
            Assert.Equal("First note", created.GetProperty("title").GetString());

            var dbPath = Path.Combine(
                Path.GetDirectoryName(workspace.Database)!,
                "plugin-data",
                NotesPluginId,
                "data.db"
            );
            Assert.True(File.Exists(dbPath), $"Expected isolated plugin SQLite DB at {dbPath}.");

            var fetched = await http.GetFromJsonAsync<JsonElement>($"{NotesPrefix}/notes/{createdId}", Token);
            Assert.Equal("Stored in SQLite", fetched.GetProperty("body").GetString());

            // CLI capability reads and writes the same store.
            using var addCmd = await http.PostAsJsonAsync(
                "/api/v1/capabilities:invokeCapability",
                new
                {
                    group = "notes",
                    action = "add",
                    argumentsJson = new Dictionary<string, string>
                    {
                        ["title"] = JsonSerializer.Serialize("CLI note"),
                        ["body"] = JsonSerializer.Serialize("Added via capability"),
                    },
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addCmd.StatusCode);
            var addCmdBody = await addCmd.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.True(addCmdBody.GetProperty("ok").GetBoolean());

            var listed = await http.GetFromJsonAsync<JsonElement>($"{NotesPrefix}/notes", Token);
            Assert.Equal(2, listed.GetArrayLength());

            using var deleteResp = await http.DeleteAsync($"{NotesPrefix}/notes/{createdId}", Token);
            Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await http.GetAsync($"{NotesPrefix}/notes/{createdId}", Token)).StatusCode
            );
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task NotesPluginEnforcesSpaceIsolationAndItemLevelAcl()
    {
        using var workspace = new PluginWorkspace();
        await StageNotesPluginAsync(workspace);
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
            $"--Access:AdminUser={AdminUser}",
            $"--Access:AdminPassword={password}",
        ]);
        await app.StartAsync(Token);
        try
        {
            var endpoint = new Uri(app.Urls.Single());
            using var adminClient = TestTls.CreateClient(endpoint, cert);
            var adminAuth = await new SessionHttpClient(adminClient).AuthenticateUserAsync(
                new() { Username = AdminUser, Password = password },
                Token
            );
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.Token);

            var sharedNoteId = await CreateNoteAsync(adminClient, "Shared note", "Visible to Alice");
            var privateNoteId = await CreateNoteAsync(adminClient, "Private note", "Hidden from Alice");

            // Create a second user and grant read-only access to a single note in admin's space.
            using var addUser = await adminClient.PostAsJsonAsync(
                "/api/v1/access:addAccessUser",
                new { username = ReaderUser, password },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addUser.StatusCode);

            using var memberClient = TestTls.CreateClient(endpoint, cert);
            var memberAuth = await new SessionHttpClient(memberClient).AuthenticateUserAsync(
                new() { Username = ReaderUser, Password = password },
                Token
            );
            memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                memberAuth.Token
            );
            memberClient.DefaultRequestHeaders.Add(SpaceHeader, adminAuth.Space);

            // Without grants: list is empty, single get returns 404, write/delete return 403.
            var beforeGrant = await memberClient.GetFromJsonAsync<JsonElement>($"{NotesPrefix}/notes", Token);
            Assert.Equal(0, beforeGrant.GetArrayLength());
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await memberClient.GetAsync($"{NotesPrefix}/notes/{sharedNoteId}", Token)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (
                    await memberClient.PostAsJsonAsync(
                        $"{NotesPrefix}/notes",
                        new { title = "Blocked", body = "" },
                        Token
                    )
                ).StatusCode
            );

            // Grant read on only the shared note node.
            var sharedNoteUri = ResourceUri.InSpace(NotesPluginId, adminAuth.Space, "notes", sharedNoteId);
            using var grantResp = await adminClient.PostAsJsonAsync(
                "/api/v1/access:configureAccessGrant",
                new
                {
                    username = ReaderUser,
                    uri = sharedNoteUri,
                    mode = "read",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, grantResp.StatusCode);

            var afterGrant = await memberClient.GetFromJsonAsync<JsonElement>($"{NotesPrefix}/notes", Token);
            var onlyNote = Assert.Single(afterGrant.EnumerateArray());
            Assert.Equal(sharedNoteId, onlyNote.GetProperty("id").GetString());

            Assert.Equal(
                HttpStatusCode.OK,
                (await memberClient.GetAsync($"{NotesPrefix}/notes/{sharedNoteId}", Token)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await memberClient.GetAsync($"{NotesPrefix}/notes/{privateNoteId}", Token)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await memberClient.DeleteAsync($"{NotesPrefix}/notes/{sharedNoteId}", Token)).StatusCode
            );

            // Data space isolation: reader's own space has no notes from admin's space.
            memberClient.DefaultRequestHeaders.Remove(SpaceHeader);
            var ownSpaceNotes = await memberClient.GetFromJsonAsync<JsonElement>($"{NotesPrefix}/notes", Token);
            Assert.Equal(0, ownSpaceNotes.GetArrayLength());
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    private static async Task<string> CreateNoteAsync(HttpClient client, string title, string body)
    {
        using var resp = await client.PostAsJsonAsync($"{NotesPrefix}/notes", new { title, body }, Token);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>(Token);
        return json.GetProperty("id").GetString()!;
    }

    private static async Task StageNotesPluginAsync(PluginWorkspace workspace)
    {
        var sourceDll = ResolveNotesAssemblyPath();
        var pluginDir = Path.Combine(workspace.Plugins, NotesPluginId);
        Directory.CreateDirectory(pluginDir);
        File.Copy(sourceDll, Path.Combine(pluginDir, NotesAssembly), overwrite: true);

        var manifestPath = Path.Combine(workspace.Plugins, PluginManifest.FileName);
        var existingToml = await File.ReadAllTextAsync(manifestPath, Token);
        await File.WriteAllTextAsync(manifestPath, $"{existingToml.TrimEnd()}\n\n[\"{NotesPluginId}\"]\n", Token);
    }

    private static string ResolveNotesAssemblyPath()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        var configuration = current.Parent?.Name ?? "Debug";
        var dir = current;
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "LazyTuiHub.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);

        var candidate = Path.Combine(
            dir.FullName,
            "examples",
            "LazyTuiHub.Plugin.Examples.Notes",
            "bin",
            configuration,
            "net10.0",
            NotesAssembly
        );
        Assert.True(File.Exists(candidate), $"Notes example plugin assembly not found at {candidate}.");
        return candidate;
    }
}
