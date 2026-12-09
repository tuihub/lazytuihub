namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed record GameFilterOption(string? Value, string Label)
{
    internal static IReadOnlyList<GameFilterOption> From(
        IEnumerable<string> values,
        GameFilterOption all,
        Func<string, string>? label = null
    ) =>
        new[] { all }
            .Concat(
                values
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .Select(value => new GameFilterOption(value, label?.Invoke(value) ?? value))
            )
            .ToArray();
}
