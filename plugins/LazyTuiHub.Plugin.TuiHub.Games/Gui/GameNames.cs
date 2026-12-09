namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal static class GameNames
{
    private const int MinutesPerHour = 60;

    internal static string DescribeInstallation(InstallationEvidence? evidence)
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

    internal static string DescribeActivity(GameActivity? value)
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
    }

    internal static string FormatSource(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return "No source";
        if (source.Equals("Personal", StringComparison.Ordinal))
            return "Personal override";
        var separator = source.IndexOf(':', StringComparison.Ordinal);
        return separator > 0
            ? LibraryText.Name(source[..separator]) + " · " + source[(separator + 1)..]
            : LibraryText.Name(source);
    }

    internal static string OriginTitle(GameOrigin origin)
    {
        if (!origin.Local)
            return LibraryText.Name(origin.Provider) + " · " + origin.Label;
        var path = origin.CurrentDevicePath;
        if (!string.IsNullOrWhiteSpace(path))
        {
            var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var folder = Path.GetFileName(trimmed);
            if (!string.IsNullOrWhiteSpace(folder))
                return "Local · " + folder;
        }
        return "Local · " + origin.Label;
    }

    internal static string Duration(long minutes) =>
        minutes < MinutesPerHour ? $"{minutes} min" : $"{minutes / MinutesPerHour} h {minutes % MinutesPerHour} min";

    internal static string Duration(TimeSpan span) => Duration(Math.Max(0L, (long)Math.Round(span.TotalMinutes)));
}
