using System.Text.RegularExpressions;

namespace LazyTuiHub.Sdk.Sqlite;

internal static partial class SqliteIdentifier
{
    [GeneratedRegex(@"\A[a-z][a-z0-9_]{0,63}\z", RegexOptions.NonBacktracking)]
    private static partial Regex Pattern();

    public static string Validate(string name, string paramName = "name")
    {
        if (string.IsNullOrEmpty(name) || !Pattern().IsMatch(name))
            throw new ArgumentException($"Identifier '{name}' must match ^[a-z][a-z0-9_]{{0,63}}$.", paramName);
        return name;
    }
}
