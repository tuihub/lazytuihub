using LazyTuiHub.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Tomlyn;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class PluginDiscoveryTests
{
    private const string CoreId = "lazytuihub.plugin.tuihub.core";
    private const string CoreAssembly = "LazyTuiHub.Plugin.TuiHub.Core.dll";
    private const string ArticlesId = "lazytuihub.plugin.tuihub.articles";
    private const string CalendarId = "lazytuihub.plugin.tuihub.calendar";
    private const string DailyJournalId = "lazytuihub.plugin.examples.daily-journal";
    private const string DailyJournalAssembly = "LazyTuiHub.Plugin.Examples.DailyJournal.dll";

    [Theory]
    [InlineData("lazytuihub.plugin.example.hello", "LazyTuiHub.Plugin.Example.Hello.dll")]
    [InlineData("lazytuihub.plugin.examples.daily-journal", "LazyTuiHub.Plugin.Examples.DailyJournal.dll")]
    [InlineData("lazytuihub.plugin.acme.v2.my-cool-tool", "LazyTuiHub.Plugin.Acme.V2.MyCoolTool.dll")]
    public void DefaultAssemblyFileNameConvertsPluginIdDeterministically(string pluginId, string expectedFileName) =>
        Assert.Equal(expectedFileName, PluginManifest.DefaultAssemblyFileName(pluginId));

    [Fact]
    public async Task ManifestTomlResolvesFixedConvertedDllWithoutScanningAndReportsDiagnostics()
    {
        var token = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        var journalSource = DailyJournalExampleTests.ResolveDailyJournalAssemblyPath();
        var journalDir = Path.Combine(workspace.Plugins, DailyJournalId);
        Directory.CreateDirectory(journalDir);
        File.Copy(journalSource, Path.Combine(journalDir, DailyJournalAssembly), overwrite: true);
        // An extra copy with another filename must not cause ambiguity because no directory scan occurs.
        File.Copy(journalSource, Path.Combine(journalDir, "ExtraCopy.dll"), overwrite: true);

        // A folder containing only a non-matching DLL filename must NOT be discovered by scanning.
        const string unmappedId = "lazytuihub.plugin.tests.unmapped";
        var unmappedDir = Path.Combine(workspace.Plugins, unmappedId);
        Directory.CreateDirectory(unmappedDir);
        File.Copy(journalSource, Path.Combine(unmappedDir, "Renamed.dll"), overwrite: true);

        const string manifest = """
            ["lazytuihub.plugin.examples.daily-journal"]

            ["lazytuihub.plugin.tests.unmapped"]

            ["lazytuihub.plugin.tuihub.core"]
            assembly = "LazyTuiHub.Plugin.TuiHub.Core.dll"
            [lazytuihub.plugin.tuihub.core]
            assembly = "LazyTuiHub.Plugin.TuiHub.Core.dll"

            ["lazytuihub.plugin.tuihub.calendar"]
            assembly = "../escape.dll"
            """;
        var manifestPath = Path.Combine(workspace.Plugins, PluginManifest.FileName);
        await File.WriteAllTextAsync(manifestPath, manifest, token);

        var diagnostics = new List<string>();
        var loaded = PluginManifest
            .Read(workspace.Plugins, diagnostics.Add)
            .ToDictionary(spec => spec.Id, StringComparer.Ordinal);

        Assert.True(loaded.ContainsKey(DailyJournalId));
        Assert.Equal(Path.Combine(DailyJournalId, DailyJournalAssembly), loaded[DailyJournalId].Assembly);
        Assert.NotNull(loaded[DailyJournalId].EntryPoints.Server);

        Assert.True(loaded.ContainsKey(unmappedId));
        Assert.Equal(Path.Combine(unmappedId, "LazyTuiHub.Plugin.Tests.Unmapped.dll"), loaded[unmappedId].Assembly);
        Assert.Null(loaded[unmappedId].EntryPoints.Server);

        Assert.Contains($"Duplicate plugin ID '{CoreId}'.", diagnostics);
        Assert.Contains(diagnostics, message =>
            message.Contains(CalendarId, StringComparison.Ordinal)
            && message.Contains("assembly", StringComparison.Ordinal)
        );

        // Unquoted dotted table header also resolves the converted DLL name.
        await File.WriteAllTextAsync(manifestPath, $"[{DailyJournalId}]\n", token);
        var unquotedDiagnostics = new List<string>();
        var unquoted = Assert.Single(PluginManifest.Read(workspace.Plugins, unquotedDiagnostics.Add));
        Assert.Empty(unquotedDiagnostics);
        Assert.Equal(DailyJournalId, unquoted.Id);
        Assert.Equal(Path.Combine(DailyJournalId, DailyJournalAssembly), unquoted.Assembly);

        await File.WriteAllTextAsync(manifestPath, "[\"broken", token);
        Assert.Throws<TomlException>(() => PluginManifest.Read(workspace.Plugins, diagnostics.Add));
    }

    [Fact]
    public async Task DualSourceDiscoveryLoadsWorkspacePluginsOverridesBuiltInAndRespectsExplicitDirectory()
    {
        var token = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        var workspacePlugins = Path.Combine(workspace.DirectoryPath, "plugins");
        Assert.False(Directory.Exists(workspacePlugins));

        // 1. Default dual-source discovery works cleanly when {workspace}/plugins does not exist.
        await using (
            var baseline = ApplicationHost.Create(["--urls=http://127.0.0.1:0", $"--config={workspace.Config}"])
        )
        {
            var runtime = baseline.Services.GetRequiredService<PluginRuntime>();
            Assert.Null(runtime.DiscoveryError);
            Assert.Empty(runtime.Warnings);
            Assert.True(runtime.IsActive(CoreId));
            Assert.True(runtime.IsActive(ArticlesId));
        }

        // 2. Adding a plugin under {workspace}/plugins loads alongside built-in plugins via fixed case conversion.
        var journalDir = Path.Combine(workspacePlugins, DailyJournalId);
        Directory.CreateDirectory(journalDir);
        var journalSource = DailyJournalExampleTests.ResolveDailyJournalAssemblyPath();
        File.Copy(journalSource, Path.Combine(journalDir, DailyJournalAssembly), overwrite: true);
        var workspaceManifest = Path.Combine(workspacePlugins, PluginManifest.FileName);
        await File.WriteAllTextAsync(workspaceManifest, $"[\"{DailyJournalId}\"]\n", token);

        await using (
            var combined = ApplicationHost.Create(["--urls=http://127.0.0.1:0", $"--config={workspace.Config}"])
        )
        {
            var runtime = combined.Services.GetRequiredService<PluginRuntime>();
            Assert.Null(runtime.DiscoveryError);
            Assert.Empty(runtime.Warnings);
            Assert.True(runtime.IsActive(CoreId));
            Assert.True(runtime.IsActive(ArticlesId));
            Assert.True(runtime.IsActive(DailyJournalId));
        }

        // 3. Same-ID workspace plugin overrides built-in, emits a warning, and preserves Required=true.
        var bundledCoreDir = Path.Combine(AppContext.BaseDirectory, "plugins", CoreId);
        var workspaceCoreDir = Path.Combine(workspacePlugins, CoreId);
        Directory.CreateDirectory(workspaceCoreDir);
        foreach (var file in Directory.EnumerateFiles(bundledCoreDir))
            File.Copy(file, Path.Combine(workspaceCoreDir, Path.GetFileName(file)), overwrite: true);
        await File.WriteAllTextAsync(
            workspaceManifest,
            $"[\"{DailyJournalId}\"]\n\n[\"{CoreId}\"]\nassembly = \"{CoreAssembly}\"\n",
            token
        );

        await using (
            var overridden = ApplicationHost.Create(["--urls=http://127.0.0.1:0", $"--config={workspace.Config}"])
        )
        {
            var runtime = overridden.Services.GetRequiredService<PluginRuntime>();
            Assert.Null(runtime.DiscoveryError);
            Assert.True(runtime.IsActive(CoreId));
            Assert.True(runtime.IsActive(DailyJournalId));
            var warning = Assert.Single(runtime.Warnings);
            Assert.Contains(CoreId, warning, StringComparison.Ordinal);
            Assert.Contains("overrides", warning, StringComparison.Ordinal);
            Assert.Throws<InvalidOperationException>(() => runtime.SetEnabled(CoreId, false));
        }

        // 4. Malformed workspace manifest.toml reports DiscoveryError without blocking built-in plugins.
        await File.WriteAllTextAsync(workspaceManifest, "[\"broken", token);
        await using (
            var malformed = ApplicationHost.Create(["--urls=http://127.0.0.1:0", $"--config={workspace.Config}"])
        )
        {
            var runtime = malformed.Services.GetRequiredService<PluginRuntime>();
            Assert.NotNull(runtime.DiscoveryError);
            Assert.Contains(workspaceManifest, runtime.DiscoveryError, StringComparison.Ordinal);
            Assert.True(runtime.IsActive(CoreId));
            Assert.True(runtime.IsActive(ArticlesId));
        }

        // 5. Explicit --plugin-directory is the sole plugin source (ignores built-in and workspace plugins).
        var soleDirectory = Path.Combine(workspace.DirectoryPath, "sole-plugins");
        var soleCoreDir = Path.Combine(soleDirectory, CoreId);
        Directory.CreateDirectory(soleCoreDir);
        foreach (var file in Directory.EnumerateFiles(bundledCoreDir))
            File.Copy(file, Path.Combine(soleCoreDir, Path.GetFileName(file)), overwrite: true);
        await File.WriteAllTextAsync(
            Path.Combine(soleDirectory, PluginManifest.FileName),
            PluginManifest.Format([new(CoreId, CoreAssembly, Required: true)]),
            token
        );

        await using var soleHost = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--config={workspace.Config}",
            $"--plugin-directory={soleDirectory}",
        ]);
        var soleRuntime = soleHost.Services.GetRequiredService<PluginRuntime>();
        Assert.Null(soleRuntime.DiscoveryError);
        Assert.Empty(soleRuntime.Warnings);
        Assert.True(soleRuntime.IsActive(CoreId));
        Assert.False(soleRuntime.IsActive(ArticlesId));
        Assert.False(soleRuntime.IsActive(DailyJournalId));
    }
}
