using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class DailyJournalExampleTests
{
    private const string DailyJournalPluginId = "lazytuihub.plugin.examples.daily-journal";
    private const string DailyJournalAssembly = "LazyTuiHub.Plugin.Examples.DailyJournal.dll";
    private const string DailyJournalPrefix = "/api/plugins/lazytuihub.plugin.examples.daily-journal";
    private const string CalendarPrefix = "/api/plugins/lazytuihub.plugin.tuihub.calendar/v1";
    private const string RssPrefix = "/api/plugins/lazytuihub.plugin.tuihub.rss/v1";
    private const string SpaceHeader = "X-LazyTuiHub-Space";
    private const string TargetDate = "2026-12-19";
    private const string CalendarEventSummary = "Architecture Sync";
    private const string ArticleTitle = "Starlight Architecture Notes";
    private const string StubApiKey = "sk-or-test-key";
    private const string StubModel = "openrouter/test-model";
    private const string StubSummary = "LLM summary: productive day reviewing Starlight docs and architecture sync.";
    private const string FeedXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <rss version="2.0">
          <channel>
            <title>Engineering Notes</title>
            <link>https://example.test/notes</link>
            <description>Daily architecture notes</description>
            <item>
              <guid>starlight-notes-1</guid>
              <title>Starlight Architecture Notes</title>
              <link>https://example.test/notes/starlight</link>
              <description>Structuring Starlight-ready plugin docs.</description>
              <pubDate>Sat, 19 Dec 2026 09:00:00 GMT</pubDate>
            </item>
          </channel>
        </rss>
        """;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task DailyJournalCollectsPeersSummarizesViaOpenRouterWritesMilestoneAndIsolatesSpaces()
    {
        using var workspace = new PluginWorkspace();
        await StageDailyJournalPluginAsync(workspace);

        string? capturedPrompt = null;
        string? capturedAuth = null;
        string? capturedModel = null;

        await using var fixture = await StartFixtureServerAsync(
            (auth, model, prompt) =>
            {
                capturedAuth = auth;
                capturedModel = model;
                capturedPrompt = prompt;
            }
        );
        var fixtureUrl = fixture.Urls.Single();

        await using var app = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--database={workspace.Database}",
            $"--plugin-directory={workspace.Plugins}",
            $"--DailyJournal:BaseUrl={fixtureUrl}/v1",
        ]);

        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new(app.Urls.Single()) };
            await SeedCalendarAndArticleAsync(http, fixtureUrl);

            // 1. Keyless fallback generation collects Calendar + Articles, exports Markdown, and writes Calendar milestone.
            using var fallbackResp = await http.PostAsync(
                $"{DailyJournalPrefix}/entries/{TargetDate}:generate",
                content: null,
                Token
            );
            Assert.Equal(HttpStatusCode.OK, fallbackResp.StatusCode);
            var fallbackEntry = await fallbackResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(TargetDate, fallbackEntry.GetProperty("date").GetString());
            Assert.False(fallbackEntry.GetProperty("usedLlm").GetBoolean());
            Assert.Equal("fallback/template", fallbackEntry.GetProperty("model").GetString());
            Assert.Equal(
                $"lazytuihub://local/examples.daily-journal/entries/{TargetDate}",
                fallbackEntry.GetProperty("resourceUri").GetString()
            );

            var fallbackActivities = fallbackEntry.GetProperty("activities").EnumerateArray().ToArray();
            var calendarActivity = Assert.Single(fallbackActivities, a =>
                a.GetProperty("source").GetString() == "calendar"
            );
            Assert.Equal(CalendarEventSummary, calendarActivity.GetProperty("title").GetString());
            Assert.StartsWith(
                "lazytuihub://local/tuihub.calendar/",
                calendarActivity.GetProperty("resourceUri").GetString(),
                StringComparison.Ordinal
            );

            var articleActivity = Assert.Single(fallbackActivities, a =>
                a.GetProperty("source").GetString() == "articles"
            );
            Assert.Equal(ArticleTitle, articleActivity.GetProperty("title").GetString());
            Assert.StartsWith(
                "lazytuihub://local/tuihub.articles/",
                articleActivity.GetProperty("resourceUri").GetString(),
                StringComparison.Ordinal
            );

            // Verify Markdown export on disk.
            var exportPath = Path.Combine(
                Path.GetDirectoryName(workspace.Database)!,
                "plugins",
                DailyJournalPluginId,
                "local",
                $"{TargetDate}.md"
            );
            Assert.True(File.Exists(exportPath), $"Expected Markdown export at {exportPath}.");
            var exportedMarkdown = await File.ReadAllTextAsync(exportPath, Token);
            Assert.Contains(CalendarEventSummary, exportedMarkdown, StringComparison.Ordinal);
            Assert.Contains(ArticleTitle, exportedMarkdown, StringComparison.Ordinal);

            // Verify Calendar milestone write-back.
            using var occurrencesResp = await http.PostAsJsonAsync(
                $"{CalendarPrefix}/occurrences:query",
                new
                {
                    rangeStartTime = $"{TargetDate}T00:00:00Z",
                    rangeEndTime = "2026-12-20T00:00:00Z",
                    viewerTimeZone = "UTC",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, occurrencesResp.StatusCode);
            var occurrences = (await occurrencesResp.Content.ReadFromJsonAsync<JsonElement>(Token))
                .GetProperty("occurrences")
                .EnumerateArray()
                .ToArray();
            var milestone = Assert.Single(occurrences, occ =>
                occ.GetProperty("icalUid").GetString() == $"daily-journal-{TargetDate}"
            );
            Assert.Equal(
                $"lazytuihub://local/examples.daily-journal/entries/{TargetDate}",
                milestone.GetProperty("uri").GetString()
            );

            // 2. Configure OpenRouter via [Capability] with SecretInput and regenerate.
            using var configureResp = await http.PostAsJsonAsync(
                "/api/v1/capabilities:invokeCapability",
                new
                {
                    group = "daily-journal",
                    action = "configure-open-router",
                    argumentsJson = new Dictionary<string, string> { ["model"] = JsonSerializer.Serialize(StubModel) },
                    secrets = new Dictionary<string, string> { ["api-key"] = StubApiKey },
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, configureResp.StatusCode);
            var configureBody = await configureResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.True(configureBody.GetProperty("ok").GetBoolean());

            using var llmResp = await http.PostAsync(
                $"{DailyJournalPrefix}/entries/{TargetDate}:generate",
                content: null,
                Token
            );
            Assert.Equal(HttpStatusCode.OK, llmResp.StatusCode);
            var llmEntry = await llmResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.True(llmEntry.GetProperty("usedLlm").GetBoolean());
            Assert.Equal(StubModel, llmEntry.GetProperty("model").GetString());
            Assert.Equal(StubSummary, llmEntry.GetProperty("summary").GetString());
            Assert.Equal($"Bearer {StubApiKey}", capturedAuth);
            Assert.Equal(StubModel, capturedModel);
            Assert.NotNull(capturedPrompt);
            Assert.Contains(CalendarEventSummary, capturedPrompt, StringComparison.Ordinal);
            Assert.Contains(ArticleTitle, capturedPrompt, StringComparison.Ordinal);

            // Regenerating must not feed the plugin's own daily-journal milestone back into activities.
            var regeneratedActivities = llmEntry.GetProperty("activities").EnumerateArray().ToArray();
            Assert.Equal(2, regeneratedActivities.Length);
            Assert.DoesNotContain(regeneratedActivities, a =>
                a.GetProperty("title").GetString()!.Contains("Daily Journal", StringComparison.Ordinal)
            );

            // 3. Global workspace search resolves to the plugin's sub-route via DeclaredResourceLink.
            var search = await http.GetFromJsonAsync<JsonElement>(
                "/api/v1/workspace:query?query=productive&limitPerPlugin=5",
                Token
            );
            var hit = Assert.Single(search.GetProperty("hits").EnumerateArray(), item =>
                item.GetProperty("pluginId").GetString() == DailyJournalPluginId
                && item.GetProperty("category").GetString() == "journal"
            );
            Assert.Equal(
                $"/plugins/{DailyJournalPluginId}/journal/entries/{TargetDate}",
                hit.GetProperty("targetPath").GetString()
            );

            // 4. Data spaces isolate entries cleanly.
            var localList = await http.GetFromJsonAsync<JsonElement>($"{DailyJournalPrefix}/entries", Token);
            Assert.Single(localList.GetProperty("entries").EnumerateArray());

            using var archiveRequest = new HttpRequestMessage(HttpMethod.Get, $"{DailyJournalPrefix}/entries");
            archiveRequest.Headers.Add(SpaceHeader, "archive");
            using var archiveResp = await http.SendAsync(archiveRequest, Token);
            Assert.Equal(HttpStatusCode.OK, archiveResp.StatusCode);
            var archiveList = await archiveResp.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Empty(archiveList.GetProperty("entries").EnumerateArray());
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
            await fixture.StopAsync(CancellationToken.None);
        }
    }

    private static async Task StageDailyJournalPluginAsync(PluginWorkspace workspace)
    {
        var sourceDll = ResolveDailyJournalAssemblyPath();
        var pluginDir = Path.Combine(workspace.Plugins, DailyJournalPluginId);
        Directory.CreateDirectory(pluginDir);
        File.Copy(sourceDll, Path.Combine(pluginDir, DailyJournalAssembly), overwrite: true);

        var manifestPath = Path.Combine(workspace.Plugins, "plugins.json");
        var existingJson = await File.ReadAllTextAsync(manifestPath, Token);
        var selections = JsonSerializer.Deserialize<List<PluginSelection>>(existingJson, WorkflowJson.Options) ?? [];
        selections.Add(new(DailyJournalPluginId, DailyJournalAssembly));
        await File.WriteAllTextAsync(manifestPath, JsonSerializer.Serialize(selections, WorkflowJson.Options), Token);
    }

    private static string ResolveDailyJournalAssemblyPath()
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
            "LazyTuiHub.Plugin.Examples.DailyJournal",
            "bin",
            configuration,
            "net10.0",
            DailyJournalAssembly
        );
        Assert.True(File.Exists(candidate), $"DailyJournal example plugin assembly not found at {candidate}.");
        return candidate;
    }

    private static async Task<WebApplication> StartFixtureServerAsync(Action<string?, string?, string?> onCompletion)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var fixture = builder.Build();
        fixture.MapGet("/feed.xml", () => Results.Text(FeedXml, "application/rss+xml"));
        fixture.MapPost("/v1/chat/completions", async (HttpRequest request) =>
        {
            var auth = request.Headers.Authorization.ToString();
            if (!string.Equals(auth, $"Bearer {StubApiKey}", StringComparison.Ordinal))
                return Results.Unauthorized();

            using var body = await JsonDocument.ParseAsync(
                request.Body,
                cancellationToken: request.HttpContext.RequestAborted
            );
            var model = body.RootElement.GetProperty("model").GetString();
            var userPrompt = body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
            onCompletion(auth, model, userPrompt);
            return Results.Ok(
                new { choices = new[] { new { message = new { role = "assistant", content = StubSummary } } } }
            );
        });
        await fixture.StartAsync(Token);
        return fixture;
    }

    private static async Task SeedCalendarAndArticleAsync(HttpClient http, string fixtureUrl)
    {
        using var calResp = await http.PostAsJsonAsync(
            $"{CalendarPrefix}/calendars",
            new
            {
                displayName = "Work",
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
                summary = CalendarEventSummary,
                description = "Review plugin SDK milestones",
                allDay = false,
                startTime = $"{TargetDate}T10:00:00Z",
                endTime = $"{TargetDate}T11:00:00Z",
            },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, eventResp.StatusCode);

        using var feedResp = await http.PostAsJsonAsync(
            $"{RssPrefix}/feeds",
            new { uri = $"{fixtureUrl}/feed.xml", displayName = "Engineering Notes" },
            Token
        );
        Assert.Equal(HttpStatusCode.OK, feedResp.StatusCode);
        var feedName = (await feedResp.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("name").GetString()!;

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
        var refreshBody = await refreshResp.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.True(refreshBody.GetProperty("ok").GetBoolean());
    }
}
