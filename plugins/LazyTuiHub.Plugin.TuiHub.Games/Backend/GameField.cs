namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record GameField(string Name, string Value, string Source)
{
    public const string Description = "Description";
    public const string Cover = "Cover";
    public const string Released = "Released";
    public const string OtherTitle = "Other title";
    public const string Developers = "Developers";
    public const string Publishers = "Publishers";

    public static IReadOnlyList<string> EditableNames { get; } =
    [Released, Developers, Publishers, OtherTitle, Cover, Description];

    public static bool IsEditable(string name) => EditableNames.Contains(name, StringComparer.Ordinal);
}
