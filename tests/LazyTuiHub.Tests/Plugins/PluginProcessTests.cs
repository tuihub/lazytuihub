using System.Net;
using System.Text.Json;
using Google.Protobuf;
using LazyTuiHub.Api.Articles.V1;
using LazyTuiHub.Api.Rss.V1;
using LazyTuiHub.Examples;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using LazyTuiHub.Plugins;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class PluginProcessTests
{
    [Fact]
    public async Task ColdStartupTogglesAndMissingAssembliesRetainTheWorkspace()
    {
        using var workspace = new PluginWorkspace();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var fixture = builder.Build();
        fixture.MapGet("/feed", () => Results.Text(RssFixture.FeedXml, "application/rss+xml"));
        await fixture.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            await workspace.SuccessAsync("plugins", "list");
            var feed = JsonParser.Default.Parse<Feed>(
                await workspace.SuccessAsync("rss", "add", "--feed-url", fixture.Urls.Single() + "/feed")
            );
            await workspace.SuccessAsync("rss", "refresh", "--name", feed.Name);
            var articles = JsonParser.Default.Parse<ListArticlesResponse>(
                await workspace.SuccessAsync("articles", "list")
            );
            var article = articles.Articles[0];
            await workspace.SuccessAsync("articles", "read", "--name", article.Name);
            var definition = await workspace.JsonAsync<PipelineDefinition>(
                "workflow",
                "definition",
                "--pipeline-name",
                "rss.ingest"
            );
            Assert.Equal(6, definition.Nodes.Count);
            Assert.Contains(definition.Nodes, node => node.Id == "record" && node.Type == "rss.record-fetch");
            Assert.Equal([new PipelinePort("store", "output")], definition.Outputs);
            var settings = Path.Combine(workspace.DirectoryPath, "settings.json");
            await File.WriteAllTextAsync(
                settings,
                "{\"refreshInterval\":\"00:00:07\",\"custom\":true}",
                TestContext.Current.CancellationToken
            );
            await workspace.SuccessAsync(
                "plugins",
                "configure",
                "--plugin",
                "lazytuihub.plugin.tuihub.rss",
                "--file",
                settings
            );

            await workspace.SuccessAsync("plugins", "disable", "--plugin", "lazytuihub.plugin.tuihub.rss");
            var disabled = await workspace.JsonAsync<PluginView>(
                "plugins",
                "inspect",
                "--plugin",
                "lazytuihub.plugin.tuihub.rss"
            );
            Assert.False(disabled.Saved.Enabled);
            Assert.Equal(
                2,
                JsonParser
                    .Default.Parse<ListArticlesResponse>(await workspace.SuccessAsync("articles", "list"))
                    .Articles.Count
            );
            Assert.Equal("disabled", disabled.Activation);
            Assert.NotEmpty(disabled.Saved.Declaration.Nodes);
            Assert.Equal("00:00:07", disabled.Saved.Settings.GetProperty("refreshInterval").GetString());
            Assert.Equal(1, (await workspace.RunAsync("workflow", "definition", "--pipeline-name", "rss.ingest")).Code);
            Assert.Equal(1, (await workspace.RunAsync("rss", "feeds")).Code);
            Assert.DoesNotContain("rss.parse", await workspace.SuccessAsync("workflow", "nodes"));
            Assert.Contains("unavailable", await workspace.SuccessAsync("plugins", "list"));

            await workspace.SuccessAsync("plugins", "enable", "--plugin", "lazytuihub.plugin.tuihub.rss");
            var dll = Path.Combine(
                workspace.Plugins,
                "lazytuihub.plugin.tuihub.rss",
                "LazyTuiHub.Plugin.TuiHub.Rss.dll"
            );
            File.Move(dll, dll + ".absent");
            var missing = await workspace.JsonAsync<PluginView>(
                "plugins",
                "inspect",
                "--plugin",
                "lazytuihub.plugin.tuihub.rss"
            );
            Assert.True(missing.Saved.Enabled);
            Assert.Equal("missing", missing.Availability);
            Assert.Equal(disabled.Saved.Declaration.Nodes.Count, missing.Saved.Declaration.Nodes.Count);
            Assert.Equal(1, (await workspace.RunAsync("workflow", "definition", "--pipeline-name", "rss.ingest")).Code);
            File.Move(dll + ".absent", dll);
            var restored = await workspace.JsonAsync<PluginView>(
                "plugins",
                "inspect",
                "--plugin",
                "lazytuihub.plugin.tuihub.rss"
            );
            Assert.Equal("active", restored.Activation);
            Assert.True(restored.Saved.Settings.GetProperty("custom").GetBoolean());
            var retained = JsonParser.Default.Parse<ListArticlesResponse>(
                await workspace.SuccessAsync("articles", "list")
            );
            Assert.Equal(2, retained.Articles.Count);
            Assert.True(retained.Articles.Single(value => value.Name == article.Name).Read);
            var restoredDefinition = await workspace.JsonAsync<PipelineDefinition>(
                "workflow",
                "definition",
                "--pipeline-name",
                "rss.ingest"
            );
            Assert.Equal(
                "00:00:07",
                restoredDefinition.Nodes.Single(node => node.Id == "timer").Settings.GetProperty("interval").GetString()
            );
            Assert.Equal(
                1,
                (await workspace.RunAsync("plugins", "cleanup", "--plugin", "lazytuihub.plugin.tuihub.rss")).Code
            );
            Assert.Equal(
                1,
                (await workspace.RunAsync("plugins", "disable", "--plugin", "lazytuihub.plugin.tuihub.core")).Code
            );

            var core = Path.Combine(
                workspace.Plugins,
                "lazytuihub.plugin.tuihub.core",
                "LazyTuiHub.Plugin.TuiHub.Core.dll"
            );
            File.Move(core, core + ".absent");
            Assert.Equal(
                "missing",
                (
                    await workspace.JsonAsync<PluginView>(
                        "plugins",
                        "inspect",
                        "--plugin",
                        "lazytuihub.plugin.tuihub.core"
                    )
                ).Availability
            );
            Assert.Equal(1, (await workspace.RunAsync("workflow", "plan", "--pipeline-name", "rss.ingest")).Code);
            Assert.Contains(
                "core",
                (await workspace.RunAsync("workflow", "plan", "--pipeline-name", "rss.ingest")).Output
            );
            File.Delete(Path.Combine(workspace.Plugins, PluginManifest.FileName));
            Assert.Equal(
                "missing",
                (
                    await workspace.JsonAsync<PluginView>(
                        "plugins",
                        "inspect",
                        "--plugin",
                        "lazytuihub.plugin.tuihub.rss"
                    )
                ).Availability
            );
            Assert.Empty(await workspace.JsonAsync<WorkflowDescription[]>("workflow", "list"));
        }
        finally
        {
            await fixture.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task DisabledBusinessRoutesDisappearAndMissingCoreStillHostsDiagnostics()
    {
        using var workspace = new PluginWorkspace();
        var manifest = workspace.ReadPlugins();
        string[] args =
        [
            "--urls=http://127.0.0.1:0",
            "--config",
            workspace.Config,
            "--plugin-directory",
            workspace.Plugins,
        ];
        await using (var initial = ApplicationHost.Create(args))
            initial.Services.GetRequiredService<PluginRuntime>().SetEnabled("lazytuihub.plugin.tuihub.rss", false);
        await using (var disabled = ApplicationHost.Create(args))
        {
            Assert.Null(disabled.Services.GetService<IRssApi>());
            await disabled.StartAsync(TestContext.Current.CancellationToken);
            try
            {
                using var http = new HttpClient { BaseAddress = new(disabled.Urls.Single()) };
                using var response = await http.GetAsync(
                    "/api/plugins/lazytuihub.plugin.tuihub.rss/v1/feeds",
                    TestContext.Current.CancellationToken
                );
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                var summary = await new ArticleHttpClient(http).SummarizeArticlesAsync(
                    new(),
                    TestContext.Current.CancellationToken
                );
                Assert.NotNull(summary);
            }
            finally
            {
                await disabled.StopAsync(CancellationToken.None);
            }
        }
        File.Delete(
            Path.Combine(
                workspace.Plugins,
                manifest.Single(spec => spec.Id == "lazytuihub.plugin.tuihub.core").Assembly
            )
        );
        await using var minimal = ApplicationHost.Create(args);
        await minimal.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            Assert.Equal(
                "missing",
                minimal
                    .Services.GetRequiredService<PluginRuntime>()
                    .List()
                    .Single(view => view.Saved.Spec.Id == "lazytuihub.plugin.tuihub.core")
                    .Availability
            );
            Assert.NotEmpty(minimal.Services.GetRequiredService<WorkflowRuntime>().List());
            Assert.DoesNotContain(minimal.Services.GetRequiredService<WorkflowRuntime>().Registry.Descriptors, item =>
                item.Type == "builtin.timer"
            );
        }
        finally
        {
            await minimal.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task UnknownNodesAndFreshMissingCoreRemainDiagnosable()
    {
        using var workspace = new PluginWorkspace();
        File.Delete(
            Path.Combine(workspace.Plugins, "lazytuihub.plugin.tuihub.core", "LazyTuiHub.Plugin.TuiHub.Core.dll")
        );
        Assert.Equal(
            "missing",
            (
                await workspace.JsonAsync<PluginView>("plugins", "inspect", "--plugin", "lazytuihub.plugin.tuihub.core")
            ).Availability
        );
        Assert.Contains("core", (await workspace.RunAsync("workflow", "plan", "--pipeline-name", "rss.ingest")).Output);
        var file = Path.Combine(workspace.DirectoryPath, "unknown.json");
        var definition = new PipelineDefinition(
            "imported",
            [PipelineNode.Create("unknown", "other.custom", new { opaque = true })],
            []
        );
        await File.WriteAllTextAsync(
            file,
            JsonSerializer.Serialize(definition, WorkflowJson.Options),
            TestContext.Current.CancellationToken
        );
        var plan = await workspace.RunAsync("workflow", "plan", "--pipeline-file", file);
        Assert.Equal(1, plan.Code);
        var described = JsonSerializer.Deserialize<WorkflowDescription>(plan.Output, WorkflowJson.Options)!;
        Assert.False(described.Executable);
        Assert.Null(Assert.Single(described.Problems).PluginId);
        Assert.True(described.Definition.Nodes[0].Settings.GetProperty("opaque").GetBoolean());
        Assert.Equal(1, (await workspace.RunAsync("workflow", "save", "--pipeline-file", file)).Code);
    }
}
