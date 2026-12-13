namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record TitleProbe(string Path, Func<FileInfo, string?> Reader)
{
    public (string? Title, string? Source) Read(InstallationDirectory directory, string? stem)
    {
        if (stem is null && Path.Contains("{stem}", StringComparison.Ordinal))
            return default;
        foreach (var file in directory.Matches(Path, stem).OfType<FileInfo>())
        {
            if (Reader(file) is { } title)
                return (title, directory.Relative(file));
        }
        return default;
    }
}
