using System.Text.Json;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record EngineLayout(
    string Id,
    JsonElement[] Entries,
    JsonElement[]? Anchors = null,
    JsonElement[]? Companions = null,
    SignatureTitle[]? Titles = null
)
{
    private sealed record Candidate(string Path, string Stem, string[] Signals);

    internal PlatformGame? Match(
        SignatureDirectory directory,
        DetectionRules.Engine engine,
        DetectionRules.Filters defaults
    )
    {
        var anchors = FileProbe.All(directory, Anchors);
        if (anchors is null)
            return null;
        foreach (var entry in Entries)
        {
            var group = Candidates(directory, entry, defaults.IgnoreEntries.Concat(engine.IgnoreEntries ?? []))
                .ToArray();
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
                || defaults
                    .GenericStems.Concat(engine.GenericStems ?? [])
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
        SignatureDirectory directory,
        JsonElement entry,
        IEnumerable<string> ignored
    )
    {
        var projectSegment = Array.IndexOf(SignatureDirectory.EntryPath(entry).Split('/'), "{project}");
        foreach (var file in directory.EntryFiles(entry, ignored, captureProject: true))
        {
            var relative = directory.Relative(file);
            var stem = Path.GetFileNameWithoutExtension(file.Name);
            var project = projectSegment < 0 ? null : relative.Split('/')[projectSegment];
            if (FileProbe.All(directory, Companions, stem, project) is { } hits)
                yield return new(relative, stem, hits);
        }
    }
}
