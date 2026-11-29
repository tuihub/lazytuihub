using System.Globalization;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class SteamLibraryCatalog(StoreManifest manifest)
{
    private sealed record Receipt(string Id, string Title, FileInfo File);

    private static readonly StringComparer Paths = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;
    private readonly Dictionary<string, Receipt> records = new(Paths);
    private readonly string appsRoot = manifest.AppsDir!.Replace('\\', '/').Split('/')[0];
    private readonly HashSet<string> skipped = new(Paths);

    public bool Contains(string path) => records.ContainsKey(path);

    public bool Skips(string path) => skipped.Contains(path);

    public bool MayContainLibraryChild(string name) =>
        name.Equals(appsRoot, StringComparison.OrdinalIgnoreCase) || SkipDirectory(name);

    private bool SkipDirectory(string name) =>
        manifest.SkipDirectories?.Any(pattern => SignatureDirectory.MatchesName(pattern, name)) == true;

    public void Read(SignatureDirectory library, CancellationToken token)
    {
        var files = library.Matches(manifest.Path!).OfType<FileInfo>().ToArray();
        if (files.Length == 0)
            return;
        foreach (var child in library.List(library.Root).OfType<DirectoryInfo>().Where(d => SkipDirectory(d.Name)))
            skipped.Add(child.FullName);

        var targets = new Dictionary<string, Receipt?>(Paths);
        var ignored = new HashSet<string>(Paths);
        foreach (var file in files)
        {
            token.ThrowIfCancellationRequested();
            var fields = SteamAppState.Read(file.FullName);
            var id = fields?.GetValueOrDefault("appid");
            var folder = fields?.GetValueOrDefault("installdir");
            if (
                string.IsNullOrEmpty(id)
                || id[0] == '0'
                || !id.All(char.IsAsciiDigit)
                || !uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out _)
                || !file.Name.Equals($"appmanifest_{id}.acf", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrEmpty(folder)
                || folder is "." or ".."
                || folder.IndexOfAny(['/', '\\']) >= 0
                || library.Resolve(manifest.AppsDir + "/" + folder, directory: true) is not DirectoryInfo target
            )
                continue;
            if (manifest.Ignore?.Contains(id, StringComparer.Ordinal) == true)
                ignored.Add(target.FullName);
            else if (
                fields!.GetValueOrDefault("name")?.Trim() is { Length: > 0 } title
                && !targets.TryAdd(target.FullName, new(id, title, file))
            )
                targets[target.FullName] = null;
        }
        foreach (var (target, receipt) in targets)
            if (receipt is not null)
                records[target] = receipt;
        ignored.ExceptWith(targets.Keys);
        skipped.UnionWith(ignored);
    }

    public PlatformGame? Identify(SignatureDirectory directory, InstallationEvidence? engine, DetectionRules rules)
    {
        if (!records.TryGetValue(directory.Root, out var receipt))
            return null;
        var entries = engine?.Entries ?? FallbackEntries(directory, rules);
        if (entries.Length == 0)
            return null;
        var source = directory.Relative(receipt.File);
        return new(
            receipt.Id,
            receipt.Title,
            "Installed",
            directory.Root,
            Installation: new(manifest.Store, null, [source], entries, source)
        );
    }

    private string[] FallbackEntries(SignatureDirectory directory, DetectionRules rules)
    {
        var ignored = rules.Defaults.IgnoreEntries.Concat(manifest.IgnoreEntries ?? []);
        foreach (var tier in manifest.Entries!)
        {
            var entries = directory
                .EntryFiles(tier, ignored)
                .Select(directory.Relative)
                .Where(path =>
                    !path.Split('/')
                        .SkipLast(1)
                        .Any(segment =>
                            rules.Traversal.SkipDirectories.Any(pattern =>
                                SignatureDirectory.MatchesName(pattern, segment)
                            )
                        )
                )
                .ToArray();
            if (entries.Length > 0)
                return entries;
        }
        return [];
    }
}
