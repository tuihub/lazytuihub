using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tomlyn;
using Tomlyn.Model;

namespace LazyTuiHub.Plugins;

public static partial class PluginManifest
{
    public const string FileName = "manifest.toml";
    private const string AssemblyField = "assembly";
    private const string RequiredField = "required";

    [GeneratedRegex(
        @"\Alazytuihub\.plugin\.(?:[a-z0-9]+(?:-[a-z0-9]+)*\.)+[a-z0-9]+(?:-[a-z0-9]+)*\z",
        RegexOptions.NonBacktracking
    )]
    private static partial Regex IdPattern();

    public static IReadOnlyList<PluginSpec> Read(string directory, Action<string> report)
    {
        var fullDirectory = Path.GetFullPath(directory);
        var manifestPath = Path.Combine(fullDirectory, FileName);
        var content = File.ReadAllText(manifestPath);
        var root = TomlSerializer.Deserialize<TomlTable>(content) ?? [];
        var entries = new List<(string Id, TomlTable Table)>();
        ExtractEntries(root, entries, report);

        var specs = new List<PluginSpec>();
        foreach (var group in entries.GroupBy(item => item.Id, StringComparer.Ordinal))
        {
            var id = group.Key;
            if (!IdPattern().IsMatch(id))
            {
                report($"Invalid plugin ID '{id}'.");
                continue;
            }
            if (group.Count() > 1)
            {
                report($"Duplicate plugin ID '{id}'.");
                continue;
            }
            if (TryBuildSpec(fullDirectory, id, group.First().Table, report) is { } spec)
                specs.Add(spec);
        }
        return specs;
    }

    internal static IReadOnlyList<DiscoveredPlugin> ReadAll(
        IReadOnlyList<PluginSource> sources,
        Action<string> report,
        Action<string>? warnOverride = null
    )
    {
        var merged = new List<DiscoveredPlugin>();
        var indexById = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            var fullDirectory = Path.GetFullPath(source.Directory);
            var manifestPath = Path.Combine(fullDirectory, FileName);
            if (source.Optional && !File.Exists(manifestPath))
                continue;

            IReadOnlyList<PluginSpec> specs;
            try
            {
                specs = Read(fullDirectory, report);
            }
            catch (Exception error) when (error is IOException or TomlException)
            {
                report($"Cannot read plugin manifest '{manifestPath}': {error.Message}");
                continue;
            }

            foreach (var spec in specs)
            {
                var discovered = new DiscoveredPlugin(spec, fullDirectory);
                if (indexById.TryGetValue(spec.Id, out var existingIndex))
                {
                    var existing = merged[existingIndex];
                    merged[existingIndex] = discovered with
                    {
                        Spec = spec with { Required = existing.Spec.Required || spec.Required },
                    };
                    warnOverride?.Invoke(
                        $"Plugin '{spec.Id}' from '{fullDirectory}' overrides '{existing.RootDirectory}'."
                    );
                }
                else
                {
                    indexById.Add(spec.Id, merged.Count);
                    merged.Add(discovered);
                }
            }
        }
        return merged;
    }

    public static string DefaultAssemblyFileName(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (!IdPattern().IsMatch(id))
            throw new ArgumentException($"Invalid plugin ID '{id}'.", nameof(id));
        const string prefix = "lazytuihub.plugin.";
        var parts = id[prefix.Length..]
            .Split('.')
            .Select(segment =>
                string.Concat(
                    segment
                        .Split('-', StringSplitOptions.RemoveEmptyEntries)
                        .Select(word => char.ToUpperInvariant(word[0]) + word[1..])
                )
            );
        return $"LazyTuiHub.Plugin.{string.Join('.', parts)}.dll";
    }

    public static string Format(IEnumerable<PluginSelection> selections)
    {
        var builder = new StringBuilder();
        var first = true;
        foreach (var selection in selections)
        {
            if (!first)
                builder.Append('\n');
            first = false;
            builder.Append("[\"").Append(EscapeTomlString(selection.Id)).Append("\"]\n");
            if (!string.IsNullOrWhiteSpace(selection.Assembly))
                builder.Append("assembly = \"").Append(EscapeTomlString(selection.Assembly)).Append("\"\n");
            if (selection.Required)
                builder.Append("required = true\n");
        }
        return builder.ToString();
    }

    private static void ExtractEntries(
        TomlTable root,
        List<(string Id, TomlTable Table)> entries,
        Action<string> report
    )
    {
        foreach (var (key, value) in root)
        {
            if (value is not TomlTable table)
            {
                report($"Invalid manifest entry '{key}': expected a plugin table.");
                continue;
            }
            if (key.Contains('.', StringComparison.Ordinal))
                entries.Add((key, table));
            else
                FlattenTable(key, table, entries);
        }
    }

    private static void FlattenTable(string prefix, TomlTable table, List<(string Id, TomlTable Table)> entries)
    {
        var hasLeafFields = table.Count == 0;
        var nested = new List<(string Key, TomlTable Table)>();
        foreach (var (key, value) in table)
        {
            if (
                value is TomlTable child
                && !string.Equals(key, AssemblyField, StringComparison.Ordinal)
                && !string.Equals(key, RequiredField, StringComparison.Ordinal)
            )
                nested.Add((key, child));
            else
                hasLeafFields = true;
        }
        if (hasLeafFields)
            entries.Add((prefix, table));
        foreach (var (key, child) in nested)
            FlattenTable($"{prefix}.{key}", child, entries);
    }

    private static PluginSpec? TryBuildSpec(string directory, string id, TomlTable table, Action<string> report)
    {
        try
        {
            var selection = ParseSelection(id, table);
            var assembly = Path.Combine(id, selection.Assembly ?? DefaultAssemblyFileName(id));
            var path = Path.Combine(directory, assembly);
            if (!File.Exists(path))
                return new(id, id, assembly, new(), selection.Required);
            var resolved = EmbeddedManifest.Read(path);
            if (!string.Equals(resolved.Id, id, StringComparison.Ordinal) || resolved.EntryPoints is null)
                throw new JsonException("The embedded manifest must declare the selected ID and its entry points.");
            if (resolved.Relations.FirstOrDefault(dependency => !IdPattern().IsMatch(dependency.Id)) is { } invalid)
                throw new JsonException($"Invalid related plugin ID '{invalid.Id}'.");
            return resolved with { Assembly = assembly, Required = selection.Required };
        }
        catch (Exception error)
            when (error is IOException or JsonException or BadImageFormatException or OverflowException)
        {
            report($"Cannot load manifest for '{id}': {error.Message}");
            return null;
        }
    }

    private static PluginSelection ParseSelection(string id, TomlTable table)
    {
        string? assembly = null;
        if (table.TryGetValue(AssemblyField, out var rawAssembly))
        {
            if (rawAssembly is not string assemblyValue)
                throw new JsonException($"'{AssemblyField}' must be a string.");
            if (
                string.IsNullOrWhiteSpace(assemblyValue)
                || !string.Equals(Path.GetFileName(assemblyValue), assemblyValue, StringComparison.Ordinal)
            )
                throw new JsonException($"'{AssemblyField}' must name the plugin DLL.");
            assembly = assemblyValue;
        }

        var required = false;
        if (table.TryGetValue(RequiredField, out var rawRequired))
        {
            if (rawRequired is not bool requiredValue)
                throw new JsonException($"'{RequiredField}' must be a boolean.");
            required = requiredValue;
        }

        return new(id, assembly, required);
    }

    private static string EscapeTomlString(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);
}
