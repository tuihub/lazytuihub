using System.Text.RegularExpressions;

namespace LazyTuiHub.Sdk;

public static partial class DaoIdentifiers
{
    private const string OfficialPluginPrefix = "lazytuihub.plugin.";
    private const int MaxSlugLength = 64;

    [GeneratedRegex(@"\A[a-z][a-z0-9_]{0,63}\z", RegexOptions.NonBacktracking)]
    private static partial Regex LogicalNamePattern();

    [GeneratedRegex(@"\A[a-z0-9._-]+\z", RegexOptions.NonBacktracking)]
    private static partial Regex OwnerIdPattern();

    [GeneratedRegex(@"\A[a-z0-9]+(?:_[a-z0-9]+)*\z", RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking)]
    private static partial Regex OwnerSlugPattern();

    public static string ValidateLogicalName(string name, string paramName = "name")
    {
        if (string.IsNullOrEmpty(name) || !LogicalNamePattern().IsMatch(name))
            throw new ArgumentException($"Identifier '{name}' must match ^[a-z][a-z0-9_]{{0,63}}$.", paramName);
        return name;
    }

    public static string OwnerSlug(string pluginId)
    {
        if (string.IsNullOrEmpty(pluginId) || !OwnerIdPattern().IsMatch(pluginId))
            throw new ArgumentException(
                $"Owner ID '{pluginId}' must contain only lowercase ASCII letters, digits, '.', '-', or '_'.",
                nameof(pluginId)
            );
        var trimmed = pluginId.StartsWith(OfficialPluginPrefix, StringComparison.Ordinal)
            ? pluginId[OfficialPluginPrefix.Length..]
            : pluginId;
        var slug = trimmed.Replace('.', '_').Replace('-', '_');
        if (string.IsNullOrEmpty(slug) || slug.Length > MaxSlugLength || !OwnerSlugPattern().IsMatch(slug))
            throw new ArgumentException($"Owner ID '{pluginId}' cannot form a valid table prefix.", nameof(pluginId));
        return slug;
    }

    public static string TablePrefix(string pluginId) => $"p_{OwnerSlug(pluginId)}__";

    public static string IndexPrefix(string pluginId) => $"i_{OwnerSlug(pluginId)}__";

    public static string Table(string pluginId, string logicalName) =>
        TablePrefix(pluginId) + ValidateLogicalName(logicalName, nameof(logicalName));

    public static string Index(string pluginId, string tableName, string indexName) =>
        IndexPrefix(pluginId)
        + ValidateLogicalName(tableName, nameof(tableName))
        + "__"
        + ValidateLogicalName(indexName, nameof(indexName));
}
