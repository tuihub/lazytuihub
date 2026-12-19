using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Tomlyn;
using Tomlyn.Extensions.Configuration;

namespace LazyTuiHub.Configuration;

public static class AppConfiguration
{
    public const string ConfigKey = "config";
    public const string WorkspaceKey = "workspace";
    public const string CompileTimeMetadataPrefix = "LazyTuiHub.Default.";
    public const string AppDirToken = "{AppDir}";
    public const string ConfigDirToken = "{ConfigDir}";

    public static IReadOnlyDictionary<string, string?> ReadCompileTimeDefaults(Assembly assembly)
    {
        var defaults = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var metadata in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (
                !metadata.Key.StartsWith(CompileTimeMetadataPrefix, StringComparison.Ordinal)
                || metadata.Key.Length == CompileTimeMetadataPrefix.Length
            )
                continue;
            defaults[metadata.Key[CompileTimeMetadataPrefix.Length..]] = metadata.Value;
        }
        return defaults;
    }

    public static IConfigurationRoot Load(string[] args, Assembly entryAssembly, string? appDirectory = null) =>
        Load(args, ReadCompileTimeDefaults(entryAssembly), appDirectory);

    public static IConfigurationRoot Load(
        string[] args,
        IReadOnlyDictionary<string, string?>? compileTimeDefaults = null,
        string? appDirectory = null
    )
    {
        var baseAppDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(appDirectory ?? AppContext.BaseDirectory));
        var bootstrapLayer = ExpandValues(compileTimeDefaults, baseAppDir, configDir: null);
        var bootstrap = BuildBootstrap(bootstrapLayer, args);

        var rawConfigPath = bootstrap[ConfigKey];
        if (string.IsNullOrWhiteSpace(rawConfigPath))
            throw new OptionsValidationException(
                ConfigKey,
                typeof(AppConfiguration),
                ["A configuration file is required. Pass --config <file>."]
            );

        var fullConfigPath = Path.GetFullPath(ExpandTokens(rawConfigPath, baseAppDir, configDir: null));
        if (!File.Exists(fullConfigPath))
            throw new OptionsValidationException(
                ConfigKey,
                typeof(AppConfiguration),
                [$"Configuration file not found: '{fullConfigPath}'."]
            );

        var configDir = Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(fullConfigPath)!);
        var layer1 = ExpandValues(compileTimeDefaults, baseAppDir, configDir);
        var layer2 = ReadConfigFile(fullConfigPath, baseAppDir, configDir);

        return new ConfigurationBuilder()
            .AddInMemoryCollection(layer1)
            .AddInMemoryCollection(layer2)
            .AddCommandLine(args)
            .AddInMemoryCollection([new KeyValuePair<string, string?>(ConfigKey, fullConfigPath)])
            .Build();
    }

    private static IConfigurationRoot BuildBootstrap(Dictionary<string, string?> compileTimeDefaults, string[] args)
    {
        try
        {
            return new ConfigurationBuilder().AddInMemoryCollection(compileTimeDefaults).AddCommandLine(args).Build();
        }
        catch (FormatException error)
        {
            throw new OptionsValidationException(
                ConfigKey,
                typeof(AppConfiguration),
                [$"Invalid command-line arguments: {error.Message}"]
            );
        }
    }

    private static Dictionary<string, string?> ReadConfigFile(
        string fullConfigPath,
        string baseAppDir,
        string configDir
    )
    {
        IConfigurationRoot fileConfig;
        try
        {
            fileConfig = new ConfigurationBuilder()
                .AddTomlFile(fullConfigPath, optional: false, reloadOnChange: false)
                .Build();
        }
        catch (Exception error) when (error is IOException or FormatException or InvalidDataException or TomlException)
        {
            throw new OptionsValidationException(
                ConfigKey,
                typeof(AppConfiguration),
                [$"Invalid configuration file '{fullConfigPath}': {error.Message}"]
            );
        }

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in fileConfig.AsEnumerable())
        {
            if (value is not null)
                values[key] = ExpandTokens(value, baseAppDir, configDir);
        }
        return values;
    }

    private static Dictionary<string, string?> ExpandValues(
        IReadOnlyDictionary<string, string?>? source,
        string baseAppDir,
        string? configDir
    )
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (source is null)
            return result;
        foreach (var (key, value) in source)
            result[key] = value is null ? null : ExpandTokens(value, baseAppDir, configDir);
        return result;
    }

    private static string ExpandTokens(string value, string baseAppDir, string? configDir)
    {
        var expanded = value.Replace(AppDirToken, baseAppDir, StringComparison.Ordinal);
        if (configDir is not null)
            expanded = expanded.Replace(ConfigDirToken, configDir, StringComparison.Ordinal);
        return expanded;
    }
}
