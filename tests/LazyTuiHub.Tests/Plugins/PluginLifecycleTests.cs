using System.Net;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class PluginLifecycleTests
{
    [Fact]
    public async Task ManifestIdentitySeparatesPublishersAndRequiresCanonicalSpelling()
    {
        using var workspace = new PluginWorkspace();
        var steam = workspace.ReadPlugins().Single(p => p.Id == "lazytuihub.plugin.tuihub.steam");
        var file = Path.GetFileName(steam.Assembly);
        var other = "lazytuihub.plugin.other.steam";
        Directory.CreateDirectory(Path.Combine(workspace.Plugins, other));
        File.Copy(Path.Combine(workspace.Plugins, steam.Assembly), Path.Combine(workspace.Plugins, other, file));
        PluginSelection[] selections =
        [
            new(steam.Id, file),
            new(other, file),
            new("steam", file),
            new("lazytuihub.plugin.Other.tools", file),
        ];
        await File.WriteAllTextAsync(
            Path.Combine(workspace.Plugins, PluginManifest.FileName),
            PluginManifest.Format(selections),
            TestContext.Current.CancellationToken
        );
        var diagnostics = new List<string>();
        var loaded = PluginManifest.Read(workspace.Plugins, diagnostics.Add);
        Assert.Equal([steam.Id], loaded.Select(spec => spec.Id));
        Assert.Contains(diagnostics, problem => problem.Contains(other));
        Assert.Contains("Invalid plugin ID 'steam'.", diagnostics);
        Assert.Contains("Invalid plugin ID 'lazytuihub.plugin.Other.tools'.", diagnostics);
    }

    [Theory]
    [InlineData("[1.0.0]", "1.0.0", true)]
    [InlineData("[1.0.0,2.0.0)", "1.5.0", true)]
    [InlineData("[1.0.0,2.0.0)", "2.0.0", false)]
    [InlineData("1.*", "2.0.0", false)]
    [InlineData("[1.0.0]", null, false)]
    [InlineData("invalid-range", "1.0.0", false)]
    public async Task ProviderActivationUsesDeclaredVersions(string range, string? installed, bool accepted)
    {
        using var workspace = new PluginWorkspace();
        var manifest = workspace.ReadPlugins().ToDictionary(p => p.Id, StringComparer.Ordinal);
        const string games = "lazytuihub.plugin.tuihub.games";
        const string provider = "lazytuihub.plugin.tuihub.steam";
        manifest[games] = manifest[games] with { Version = installed };
        manifest[provider] = manifest[provider] with { Requires = [new(games, range)] };
        using var http = new HttpClient();
        await using var app = PluginTestHost.Create(
            workspace.Database,
            http,
            workspace.Plugins,
            specs: manifest.Values.ToArray()
        );
        var plugins = app.Services.GetRequiredService<PluginRuntime>().List();
        var steam = plugins.Single(p => p.Saved.Spec.Id == "lazytuihub.plugin.tuihub.steam");
        Assert.Equal(accepted ? "active" : "blocked", steam.Activation);
        if (!accepted)
            Assert.Contains(range, steam.Reason);
        Assert.Equal("active", plugins.Single(p => p.Saved.Spec.Id == "lazytuihub.plugin.tuihub.core").Activation);
    }

    [Fact]
    public async Task HooksAreExplicitAndDisabledMaintenanceDoesNotActivateCapabilities()
    {
        using var workspace = new PluginWorkspace();
        var spec = new PluginSpec(
            "lazytuihub.plugin.tests.probe",
            "Probe",
            typeof(ProbePlugin).Assembly.Location,
            new(typeof(ProbePlugin).FullName!)
        );
        using var http = new HttpClient();
        await using (var app = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [spec]))
        {
            var runtime = app.Services.GetRequiredService<PluginRuntime>();
            var state = app.Services.GetRequiredService<ProbeState>();
            Assert.Equal(0, state.Cleanups);
            Assert.Equal(0, state.Uninstalls);
            await runtime.InvokeHookAsync(
                "lazytuihub.plugin.tests.probe",
                "cleanup",
                app.Services,
                TestContext.Current.CancellationToken
            );
            Assert.Equal(1, state.Cleanups);
            Assert.Equal("active", Assert.Single(runtime.List()).Activation);
            runtime.SetEnabled("lazytuihub.plugin.tests.probe", false);
            Assert.Single(runtime.Workflows.Registry.Descriptors);
            using var service = new PluginTaskService(runtime, app.Services);
            await service.StartAsync(TestContext.Current.CancellationToken);
            await state.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await service.StopAsync(TestContext.Current.CancellationToken);
            await state.Stopped.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(
                "stopped",
                Assert.Single(await runtime.Tasks.ListAsync(TestContext.Current.CancellationToken)).State
            );
        }
        await using (var disabled = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: [spec]))
        {
            var runtime = disabled.Services.GetRequiredService<PluginRuntime>();
            Assert.Null(disabled.Services.GetService<ProbeState>());
            Assert.Empty(runtime.Workflows.Registry.Descriptors);
            Assert.Equal(
                "unavailable",
                Assert.Single(await runtime.Tasks.ListAsync(TestContext.Current.CancellationToken)).State
            );
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                runtime.InvokeHookAsync(
                    "lazytuihub.plugin.tests.probe",
                    "cleanup",
                    disabled.Services,
                    TestContext.Current.CancellationToken
                )
            );
        }
        await using var maintenance = PluginTestHost.Create(
            workspace.Database,
            http,
            workspace.Plugins,
            new()
            {
                ["command"] = "plugins",
                ["action"] = "uninstall",
                ["plugin"] = "lazytuihub.plugin.tests.probe",
            },
            specs: [spec]
        );
        var manager = maintenance.Services.GetRequiredService<PluginRuntime>();
        Assert.Equal("maintenance", Assert.Single(manager.List()).Activation);
        Assert.Empty(manager.Workflows.Registry.Descriptors);
        Assert.Equal(
            "unavailable",
            Assert.Single(await manager.Tasks.ListAsync(TestContext.Current.CancellationToken)).State
        );
        var maintainedState = maintenance.Services.GetRequiredService<ProbeState>();
        Assert.Equal(0, maintainedState.Cleanups);
        Assert.Equal(0, maintainedState.Uninstalls);
        await manager.InvokeHookAsync(
            "lazytuihub.plugin.tests.probe",
            "uninstall",
            maintenance.Services,
            TestContext.Current.CancellationToken
        );
        Assert.Equal(1, maintainedState.Uninstalls);
    }

    [Fact]
    public async Task RequiredServicesBlockDependentsWithoutBlockingIndependentPlugins()
    {
        using var workspace = new PluginWorkspace();
        var probe = new PluginSpec(
            "lazytuihub.plugin.tests.probe",
            "Probe",
            typeof(ProbePlugin).Assembly.Location,
            new(typeof(ProbePlugin).FullName!)
        );
        PluginSpec[] manifest =
        [
            probe with
            {
                Id = "lazytuihub.plugin.tests.missing",
                Assembly = "absent.dll",
            },
            probe with
            {
                Id = "lazytuihub.plugin.tests.depends-missing",
                Requires = [new("lazytuihub.plugin.tests.missing")],
            },
            probe with
            {
                Id = "lazytuihub.plugin.tests.failed",
                EntryPoints = new(typeof(FailedActivationPlugin).FullName!),
            },
            probe with
            {
                Id = "lazytuihub.plugin.tests.depends-failed",
                Requires = [new("lazytuihub.plugin.tests.failed")],
            },
            probe,
        ];
        using var http = new HttpClient();
        await using var app = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: manifest);
        var runtime = app.Services.GetRequiredService<PluginRuntime>();
        var states = runtime.List().ToDictionary(view => view.Saved.Spec.Id, StringComparer.Ordinal);
        Assert.Equal("active", states["lazytuihub.plugin.tests.probe"].Activation);
        Assert.Equal("missing", states["lazytuihub.plugin.tests.missing"].Availability);
        Assert.Equal("failed", states["lazytuihub.plugin.tests.failed"].Activation);
        Assert.Equal("blocked", states["lazytuihub.plugin.tests.depends-missing"].Activation);
        Assert.Equal("blocked", states["lazytuihub.plugin.tests.depends-failed"].Activation);
        Assert.Equal("probe.node", Assert.Single(runtime.Workflows.Registry.Descriptors).Type);
    }

    [Fact]
    public void PluginDbTransactionRollsBackDataAndReceiptsTogether()
    {
        using var workspace = new PluginWorkspace();
        using var source = new SqliteDatabase(workspace.Database);
        const string owner = "lazytuihub.plugin.tests.tx";
        var table = DaoIdentifiers.Table(owner, "example");
        new SchemaMigrator(source).Migrate(
            owner,
            [MigrationStep.Sql("20261213_01_init", $"CREATE TABLE {table} (id TEXT PRIMARY KEY)")]
        );
        var db = new PluginDb(source, owner, new(singleSpace: true));
        Assert.Throws<InvalidOperationException>(() =>
            db.Transaction("example", AccessMode.Write, (connection, transaction) =>
            {
                using var write = connection.CreateCommand();
                write.Transaction = transaction;
                write.CommandText = $"INSERT INTO {table} VALUES ('entry')";
                write.ExecuteNonQuery();
                db.WriteReceipt(connection, transaction, "example.create", "req-1", "entry", "hash-1");
                throw new InvalidOperationException("Deliberate failure.");
            })
        );
        using var check = source.Open();
        using var query = check.CreateCommand();
        query.CommandText = $"SELECT (SELECT count(*) FROM {table}) + (SELECT count(*) FROM _sys_receipts)";
        Assert.Equal(0L, query.ExecuteScalar());
    }

    [Fact]
    public async Task PluginDataDirectoryAndTransportServiceGuardsAndWebAssetsBehaveAsContracted()
    {
        var token = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        var probeLocation = typeof(ProbePlugin).Assembly.Location;
        PluginSpec[] specs =
        [
            new(
                "lazytuihub.plugin.tests.data-dir",
                "DataDir",
                probeLocation,
                new(typeof(DataDirAndKeyedHandlerPlugin).FullName)
            ),
            new(
                "lazytuihub.plugin.tests.bad-client",
                "BadClient",
                probeLocation,
                new(typeof(UnkeyedHttpClientPlugin).FullName)
            ),
            new(
                "lazytuihub.plugin.tests.bad-handler",
                "BadHandler",
                probeLocation,
                new(typeof(UnkeyedHttpHandlerPlugin).FullName)
            ),
            new(
                "lazytuihub.plugin.tests.reserved-assets-page",
                "ReservedAssetsPage",
                probeLocation,
                new(typeof(ReservedAssetsPagePlugin).FullName)
            ),
        ];

        await using (var app = PluginTestHost.Create(workspace.Database, http, workspace.Plugins, specs: specs))
        {
            var runtime = app.Services.GetRequiredService<PluginRuntime>();
            var views = runtime.List().ToDictionary(view => view.Saved.Spec.Id, StringComparer.Ordinal);
            Assert.Equal("active", views["lazytuihub.plugin.tests.data-dir"].Activation);
            Assert.Equal("failed", views["lazytuihub.plugin.tests.bad-client"].Activation);
            Assert.Contains(
                "keyed",
                views["lazytuihub.plugin.tests.bad-client"].Reason,
                StringComparison.OrdinalIgnoreCase
            );
            Assert.Equal("failed", views["lazytuihub.plugin.tests.bad-handler"].Activation);
            Assert.Contains(
                "keyed",
                views["lazytuihub.plugin.tests.bad-handler"].Reason,
                StringComparison.OrdinalIgnoreCase
            );
            Assert.Equal("failed", views["lazytuihub.plugin.tests.reserved-assets-page"].Activation);
            Assert.Contains(
                "assets",
                views["lazytuihub.plugin.tests.reserved-assets-page"].Reason,
                StringComparison.OrdinalIgnoreCase
            );

            var recorder = app.Services.GetRequiredService<RecordedDataDirectory>();
            Assert.Equal(
                Path.Combine(
                    Path.GetDirectoryName(workspace.Database)!,
                    "plugin-data",
                    "lazytuihub.plugin.tests.data-dir"
                ),
                recorder.Path
            );
        }

        const string articlesId = "lazytuihub.plugin.tuihub.articles";
        using var webWorkspace = new PluginWorkspace();
        string[] hostArgs =
        [
            "--urls=http://127.0.0.1:0",
            $"--config={webWorkspace.Config}",
            $"--plugin-directory={webWorkspace.Plugins}",
        ];
        await using (var host = ApplicationHost.Create(hostArgs))
        {
            await host.StartAsync(token);
            try
            {
                var runtime = host.Services.GetRequiredService<PluginRuntime>();
                Assert.True(runtime.TryGetActiveAssembly(articlesId, out var activeAssembly));
                Assert.NotNull(activeAssembly);

                using var client = new HttpClient { BaseAddress = new(host.Urls.Single()) };
                using var index = await client.GetAsync($"/plugins/{articlesId}/assets/index.js", token);
                Assert.Equal(HttpStatusCode.OK, index.StatusCode);
                Assert.StartsWith("\"", Assert.Single(index.Headers.GetValues("ETag")), StringComparison.Ordinal);
                Assert.Contains("mount", await index.Content.ReadAsStringAsync(token), StringComparison.Ordinal);

                using var style = await client.GetAsync($"/plugins/{articlesId}/assets/style.css", token);
                Assert.Equal(HttpStatusCode.OK, style.StatusCode);

                using var traversal = await client.GetAsync($"/plugins/{articlesId}/assets/..%2findex.js", token);
                Assert.Equal(HttpStatusCode.NotFound, traversal.StatusCode);

                using var backslashTraversal = await client.GetAsync(
                    $"/plugins/{articlesId}/assets/..%5cindex.js",
                    token
                );
                Assert.Equal(HttpStatusCode.NotFound, backslashTraversal.StatusCode);

                runtime.SetEnabled(articlesId, false);
            }
            finally
            {
                await host.StopAsync(CancellationToken.None);
            }
        }

        await using var disabledHost = ApplicationHost.Create(hostArgs);
        await disabledHost.StartAsync(token);
        try
        {
            var disabledRuntime = disabledHost.Services.GetRequiredService<PluginRuntime>();
            Assert.False(disabledRuntime.IsActive(articlesId));
            Assert.False(disabledRuntime.TryGetActiveAssembly(articlesId, out var inactiveAssembly));
            Assert.Null(inactiveAssembly);

            using var client = new HttpClient { BaseAddress = new(disabledHost.Urls.Single()) };
            using var missing = await client.GetAsync($"/plugins/{articlesId}/assets/index.js", token);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }
        finally
        {
            await disabledHost.StopAsync(CancellationToken.None);
        }
    }

    private sealed record RecordedDataDirectory(string Path);

    private sealed class ProbeState
    {
        public int Cleanups { get; set; }
        public int Uninstalls { get; set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Stopped { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class ProbePlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            registration.Services.AddSingleton<ProbeState>();
            registration.RegisterNodes = (nodes, _) =>
                nodes.Register(new("probe.node", "probe", [], []), (_, _) => Task.CompletedTask);
            registration.Hooks = new(
                (services, _) =>
                {
                    services.GetRequiredService<ProbeState>().Cleanups++;
                    return Task.CompletedTask;
                },
                (services, _) =>
                {
                    services.GetRequiredService<ProbeState>().Uninstalls++;
                    return Task.CompletedTask;
                }
            );
            registration.Tasks.Add(new("probe.task", [], async (services, token) =>
                {
                    var state = services.GetRequiredService<ProbeState>();
                    state.Started.TrySetResult();
                    try
                    {
                        await Task.Delay(Timeout.Infinite, token);
                    }
                    finally
                    {
                        state.Stopped.TrySetResult();
                    }
                }));
        }
    }

    private sealed class FailedActivationPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            registration.RegisterNodes = (nodes, _) =>
                nodes.Register(new("failed.node", "failed", [], []), (_, _) => Task.CompletedTask);
            registration.MapEndpoints = _ => throw new InvalidOperationException("Deliberate activation failure.");
        }
    }

    private sealed class DataDirAndKeyedHandlerPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration)
        {
            registration.Services.AddSingleton(new RecordedDataDirectory(registration.PluginDataDirectory));
            registration.Services.AddKeyedSingleton<HttpMessageHandler>(registration.Id, (_, _) =>
                new HttpClientHandler()
            );
        }
    }

    private sealed class UnkeyedHttpClientPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration) =>
            registration.Services.AddSingleton(_ => new HttpClient());
    }

    private sealed class UnkeyedHttpHandlerPlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration) =>
            registration.Services.AddSingleton<HttpMessageHandler>(_ => new HttpClientHandler());
    }

    private sealed class ReservedAssetsPagePlugin : IApplicationPlugin
    {
        public void Configure(PluginRegistration registration) =>
            registration.Pages.Add(new("assets", "Reserved", "box", null, 0));
    }
}
