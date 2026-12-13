namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record EngineLayout(
    string Id,
    EntryPattern[] Entries,
    FileProbe[]? Anchors = null,
    FileProbe[]? Companions = null,
    TitleProbe[]? Titles = null
)
{
    private sealed record Candidate(string Path, string Stem, string[] Signals);

    internal PlatformGame? Match(InstallationDirectory directory, EngineDefinition engine)
    {
        var anchors = FileProbe.All(directory, Anchors);
        if (anchors is null)
            return null;
        var ignored = engine.IgnoreEntries is { Length: > 0 } extra
            ? [.. InstallationDirectory.DefaultIgnoredEntries, .. extra]
            : InstallationDirectory.DefaultIgnoredEntries;
        foreach (var entry in Entries)
        {
            var group = Candidates(directory, entry, ignored).ToArray();
            if (group.Length == 0)
                continue;
            var stems = group.Select(candidate => candidate.Stem).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var stem = stems.Length == 1 ? stems[0] : null;
            var (title, source) = (Titles ?? [])
                .Select(reader => reader.Read(directory, stem))
                .FirstOrDefault(value => value.Title is not null);
            var suffix = (engine.StripStemSuffixes ?? []).FirstOrDefault(s =>
                stem?.EndsWith(s, StringComparison.OrdinalIgnoreCase) == true
            );
            if (suffix is not null)
                stem = stem![..^suffix.Length];
            var fallback =
                string.IsNullOrWhiteSpace(stem)
                || InstallationDirectory
                    .DefaultGenericStems.Concat(engine.GenericStems ?? [])
                    .Contains(stem, StringComparer.OrdinalIgnoreCase)
                    ? new DirectoryInfo(directory.Root).Name
                    : stem;
            var evidence = new InstallationEvidence(
                null,
                engine.Name,
                anchors.Concat(group.SelectMany(c => c.Signals)).Distinct(StringComparer.Ordinal).ToArray(),
                group.Select(c => c.Path).ToArray(),
                source,
                engine.Id + "/" + Id
            );
            return new(directory.Root, title ?? fallback, "Installed", directory.Root, Installation: evidence);
        }
        return null;
    }

    private IEnumerable<Candidate> Candidates(
        InstallationDirectory directory,
        EntryPattern entry,
        IReadOnlyCollection<string> ignored
    )
    {
        var projectSegment = Array.IndexOf(entry.Path.Split('/'), "{project}");
        foreach (
            var file in directory.EntryFiles(
                entry.Path,
                ignored,
                requireExtensionless: entry.RequireExtensionless,
                captureProject: true
            )
        )
        {
            var relative = directory.Relative(file);
            var stem = Path.GetFileNameWithoutExtension(file.Name);
            var project = projectSegment < 0 ? null : relative.Split('/')[projectSegment];
            if (FileProbe.All(directory, Companions, stem, project) is { } hits)
                yield return new(relative, stem, hits);
        }
    }
}
