using Avalonia.Data.Converters;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "MA0182",
    Justification = "Referenced in compiled Avalonia XAML."
)]
internal static class GameNames
{
    public static FuncValueConverter<InstallationEvidence, string> Detection { get; } = new(DescribeInstallation);

    private static string DescribeInstallation(InstallationEvidence? evidence)
    {
        if (evidence is null)
            return string.Empty;
        var lines = new List<string>();
        if (evidence.Store is { } store)
            lines.Add(LibraryText.Name(store) + " installation record");
        if (evidence.Engine is { } engine)
            lines.Add(engine);
        lines.Add("Detected from " + string.Join(", ", evidence.Signals));
        if (evidence.Entries.Length > 0)
            lines.Add("Launch files: " + string.Join(", ", evidence.Entries));
        if (evidence.TitleFile is { } file)
            lines.Add("Title from " + file);
        if (evidence.Hints is { } hints)
            foreach (var (provider, id) in hints)
                lines.Add($"Unverified {LibraryText.Name(provider)} ID: {id}");
        return string.Join(Environment.NewLine, lines);
    }

    public static FuncValueConverter<GameActivity, string> Activity { get; } =
        new(value =>
        {
            if (value is null)
                return string.Empty;
            var lines = new List<string>();
            if (value.TotalMinutes is { } total)
                lines.Add($"{Duration(total)} played");
            else
                lines.Add("Total playtime not disclosed");
            if (value.RecentMinutes is { } recent)
                lines.Add($"{Duration(recent)} in the last two weeks");
            if (value.LastPlayed is { } last)
                lines.Add($"Last played {last.ToLocalTime():g}");
            lines.AddRange(
                value.PlatformMinutes.Where(item => item.Value > 0).Select(item => $"{item.Key} {Duration(item.Value)}")
            );
            return string.Join(" · ", lines);
        });

    private const int MinutesPerHour = 60;

    internal static string Duration(long minutes) =>
        minutes < MinutesPerHour ? $"{minutes} min" : $"{minutes / MinutesPerHour} h {minutes % MinutesPerHour} min";

    public static FuncValueConverter<string, string> Platform { get; } =
        new(id => LibraryText.Name(id ?? string.Empty));
}
