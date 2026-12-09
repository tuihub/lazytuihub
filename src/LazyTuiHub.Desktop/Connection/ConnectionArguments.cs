namespace LazyTuiHub.Desktop.Connection;

internal static class ConnectionArguments
{
    public static string[] ForTarget(string[] arguments, string target, bool remote) =>
        [
            .. Without(arguments, IsConnectionOption),
            "--endpoint",
            remote ? target : string.Empty,
            "--database",
            remote ? string.Empty : target,
            "--Access:Session",
            string.Empty,
            "--Access:Account",
            string.Empty,
        ];

    public static string[] WithSession(string[] arguments, string? bearer) =>
        [
            .. Without(arguments, key => key.Equals("Access:Session", StringComparison.OrdinalIgnoreCase)),
            "--Access:Session",
            bearer ?? string.Empty,
        ];

    private static bool IsConnectionOption(string key) =>
        key.Equals("database", StringComparison.OrdinalIgnoreCase)
        || key.Equals("endpoint", StringComparison.OrdinalIgnoreCase)
        || key.Equals("Access:Session", StringComparison.OrdinalIgnoreCase)
        || key.Equals("Access:Account", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> Without(string[] arguments, Func<string, bool> excluded)
    {
        using var iterator = ((IEnumerable<string>)arguments).GetEnumerator();
        while (iterator.MoveNext())
        {
            var argument = iterator.Current;
            var key = argument.Split('=', 2)[0].TrimStart('-', '/');
            if (!excluded(key))
                yield return argument;
            else if (!argument.Contains('='))
                iterator.MoveNext();
        }
    }
}
