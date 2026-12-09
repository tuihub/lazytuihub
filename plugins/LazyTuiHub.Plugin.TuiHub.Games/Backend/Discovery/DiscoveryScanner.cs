namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class DiscoveryScanner(DetectionRules rules) : IInstallationScanner
{
    public string Id => "discover";
    public string Name => "Discover installed games";
    public string Description => "Search a folder or drive for store installations and game engine files.";

    public InstallationScan Scan(string root, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var catalogs = rules
            .StoreManifests.Where(m => m.Kind is "steam-acf")
            .ToDictionary(m => m.Id, m => new SteamLibraryCatalog(m), StringComparer.Ordinal);
        var start = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)));
        if (ClaimedByAncestor(start, rules, catalogs, token))
            return new([], []);
        var games = new List<PlatformGame>();
        var unreadable = new List<ScanGap>();
        var pending = new Stack<DirectoryInfo>();
        pending.Push(start);
        while (pending.TryPop(out var directory))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var view = new SignatureDirectory(directory.FullName);
                var children = view.List(view.Root);
                if (rules.Identify(view, catalogs) is { } game)
                {
                    games.Add(game);
                    continue;
                }
                foreach (var catalog in catalogs.Values)
                    catalog.Read(view, token);
                foreach (
                    var child in children
                        .OfType<DirectoryInfo>()
                        .Reverse()
                        .Where(child => CanVisit(child, rules, catalogs))
                )
                    pending.Push(child);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (directory == start)
                    throw;
                unreadable.Add(new(directory.FullName));
            }
        }
        return new(games, unreadable);
    }

    private static bool CanVisit(
        DirectoryInfo child,
        DetectionRules rules,
        Dictionary<string, SteamLibraryCatalog> catalogs
    ) =>
        !(OperatingSystem.IsLinux() && child.FullName is "/dev" or "/sys" or "/proc")
        && !Skips(catalogs, child.FullName)
        && !rules.Traversal.SkipDirectories.Any(pattern => SignatureDirectory.MatchesName(pattern, child.Name));

    // A selected subfolder of a known library inherits the same receipt and subtree ownership as a drive scan.
    private static bool ClaimedByAncestor(
        DirectoryInfo start,
        DetectionRules rules,
        Dictionary<string, SteamLibraryCatalog> catalogs,
        CancellationToken token
    )
    {
        for (var child = start; child.Parent is { } parent; child = parent)
        {
            token.ThrowIfCancellationRequested();
            foreach (var catalog in catalogs.Values.Where(c => c.MayContainLibraryChild(child.Name)))
                catalog.Read(new SignatureDirectory(parent.FullName), token);
        }
        for (DirectoryInfo? ancestor = start; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (Skips(catalogs, ancestor.FullName))
                return true;
            if (
                ancestor != start
                && catalogs.Values.Any(c => c.Contains(ancestor.FullName))
                && rules.Identify(new SignatureDirectory(ancestor.FullName), catalogs) is not null
            )
                return true;
        }
        return false;
    }

    private static bool Skips(Dictionary<string, SteamLibraryCatalog> catalogs, string path) =>
        catalogs.Values.Any(c => c.Skips(path)) && !catalogs.Values.Any(c => c.Contains(path));
}
