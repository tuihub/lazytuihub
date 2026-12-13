namespace LazyTuiHub.Plugin.TuiHub.Games;

internal abstract record FileProbe
{
    public static FileProbe Path(string pattern) => new PathProbe(pattern, null);

    public static FileProbe Magic(string pattern, byte[] bytes) => new PathProbe(pattern, bytes);

    public static FileProbe Any(params FileProbe[] choices) => new AnyProbe(choices);

    public abstract string? Match(InstallationDirectory directory, string? stem, string? project);

    public static string[]? All(
        InstallationDirectory directory,
        IReadOnlyList<FileProbe>? probes,
        string? stem = null,
        string? project = null
    )
    {
        var result = new List<string>();
        foreach (var probe in probes ?? [])
        {
            if (probe.Match(directory, stem, project) is not { } hit)
                return null;
            result.Add(hit);
        }
        return result.ToArray();
    }

    private sealed record PathProbe(string Pattern, byte[]? Bytes) : FileProbe
    {
        public override string? Match(InstallationDirectory directory, string? stem, string? project)
        {
            var matches = directory.Matches(Pattern, stem, project);
            if (Bytes is not null)
                matches = matches.OfType<FileInfo>().Where(file => InstallationDirectory.HasBytes(file, Bytes));
            return matches.Select(directory.Relative).FirstOrDefault();
        }
    }

    private sealed record AnyProbe(FileProbe[] Choices) : FileProbe
    {
        public override string? Match(InstallationDirectory directory, string? stem, string? project) =>
            Choices.Select(choice => choice.Match(directory, stem, project)).FirstOrDefault(hit => hit is not null);
    }
}
