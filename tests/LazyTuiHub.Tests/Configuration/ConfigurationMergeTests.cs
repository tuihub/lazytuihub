using System.Diagnostics;
using LazyTuiHub.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class ConfigurationMergeTests
{
    [Fact]
    public async Task ThreeLayerPrecedenceMergesCompileTimeConfigFileAndCliWithIdenticalKeys()
    {
        var token = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        var appDir = Path.Combine(workspace.DirectoryPath, "portable-app");
        Directory.CreateDirectory(appDir);
        var defaultConfig = Path.Combine(appDir, "config.toml");
        await File.WriteAllTextAsync(
            defaultConfig,
            """
            workspace = "{ConfigDir}/ws-from-file"

            [Access]
            Enabled = true

            [Cluster]
            Id = "file-node"

            [[Cluster.Peers]]
            Url = "https://peer-a.example/"
            Token = "secret-a"
            """,
            token
        );

        var compileTimeDefaults = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["config"] = "{AppDir}/config.toml",
            ["workspace"] = "{AppDir}/ws-compile",
            ["urls"] = "http://127.0.0.1:5170",
            ["Access:Enabled"] = "false",
            ["Cluster:Id"] = "compile-node",
        };

        var merged = AppConfiguration.Load(
            ["--Cluster:Id=cli-node", "--Cluster:Peers:0:Url=https://peer-cli.example/"],
            compileTimeDefaults,
            appDir
        );

        Assert.Equal(Path.GetFullPath(defaultConfig), merged["config"]);
        Assert.Equal("http://127.0.0.1:5170", merged["urls"]);
        Assert.Equal(Path.Combine(appDir, "ws-from-file"), Path.GetFullPath(merged["workspace"]!));
        Assert.True(merged.GetValue<bool>("Access:Enabled"));
        Assert.Equal("cli-node", merged["Cluster:Id"]);
        Assert.Equal("https://peer-cli.example/", merged["Cluster:Peers:0:Url"]);
        Assert.Equal("secret-a", merged["Cluster:Peers:0:Token"]);

        // CLI --config overrides compile-time default config path.
        var overrideConfig = Path.Combine(workspace.DirectoryPath, "override.toml");
        await File.WriteAllTextAsync(overrideConfig, "urls = \"http://127.0.0.1:6000\"\n", token);
        var overridden = AppConfiguration.Load(["--config", overrideConfig], compileTimeDefaults, appDir);
        Assert.Equal(Path.GetFullPath(overrideConfig), overridden["config"]);
        Assert.Equal("http://127.0.0.1:6000", overridden["urls"]);
        Assert.Equal(Path.Combine(appDir, "ws-compile"), Path.GetFullPath(overridden["workspace"]!));
    }

    [Fact]
    public async Task MissingOrMalformedConfigFileAndMissingWorkspaceFailFast()
    {
        var token = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();

        Assert.Throws<OptionsValidationException>(() => AppConfiguration.Load([], compileTimeDefaults: null));

        var missingPath = Path.Combine(workspace.DirectoryPath, "does-not-exist.toml");
        Assert.Throws<OptionsValidationException>(() => AppConfiguration.Load(["--config", missingPath]));

        var malformedPath = Path.Combine(workspace.DirectoryPath, "broken.toml");
        await File.WriteAllTextAsync(malformedPath, "[\"broken", token);
        Assert.Throws<OptionsValidationException>(() => AppConfiguration.Load(["--config", malformedPath]));

        var emptyPath = Path.Combine(workspace.DirectoryPath, "empty.toml");
        await File.WriteAllTextAsync(emptyPath, "# valid toml without workspace\n", token);
        var error = Assert.Throws<OptionsValidationException>(() =>
            ApplicationHost.Create(["--config", emptyPath, "--urls=http://127.0.0.1:0"])
        );
        Assert.Contains("workspace", error.Message, StringComparison.OrdinalIgnoreCase);

        Assert.Empty(AppConfiguration.ReadCompileTimeDefaults(typeof(ApplicationHost).Assembly));
    }

    [Fact]
    public async Task EnvironmentVariablesAreCompletelyIgnoredByMergerAndHost()
    {
        var token = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        var probeKey = $"LAZYTUIHUB_ENV_IMMUNITY_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(probeKey, "leaked");
        try
        {
            var merged = AppConfiguration.Load(["--config", workspace.Config]);
            Assert.Null(merged[probeKey]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(probeKey, null);
        }

        // Verify in an isolated child process that process env vars (config, workspace, Access__Enabled, ASPNETCORE_URLS) are ignored.
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(typeof(ApplicationHost).Assembly.Location);
        start.ArgumentList.Add("--command");
        start.ArgumentList.Add("plugins");
        start.ArgumentList.Add("--action");
        start.ArgumentList.Add("list");
        start.Environment["config"] = workspace.Config;
        start.Environment["workspace"] = workspace.DirectoryPath;
        start.Environment["ASPNETCORE_URLS"] = "http://127.0.0.1:19999";
        start.Environment["Access__Enabled"] = "true";

        using var process = Process.Start(start)!;
        var stderr = await process.StandardError.ReadToEndAsync(token);
        await process.WaitForExitAsync(token);
        Assert.NotEqual(0, process.ExitCode);
        Assert.Contains("--config", stderr, StringComparison.Ordinal);
    }
}
