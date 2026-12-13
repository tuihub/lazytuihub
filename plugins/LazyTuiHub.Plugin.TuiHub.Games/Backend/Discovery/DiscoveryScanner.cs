namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class DiscoveryScanner(
    IEnumerable<IEngineInstallationProbe> engineProbes,
    IEnumerable<IStoreInstallationProbe> storeProbes
) : IInstallationScanner
{
    private readonly IEngineInstallationProbe[] engines = engineProbes.OrderBy(probe => probe.Order).ToArray();
    private readonly IStoreInstallationProbe[] stores = storeProbes.OrderBy(probe => probe.Order).ToArray();

    public string Id => "discover";
    public string Name => "Discover installed games";
    public string Description => "Search a folder or drive for store installations and game engine files.";

    public InstallationScan Scan(string root, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var sessions = stores.Select(store => store.BeginScan()).ToArray();
        var start = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)));
        if (ClaimedByAncestor(start, sessions, token))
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
                var view = new InstallationDirectory(directory.FullName);
                var children = view.List(view.Root);
                if (Identify(view, sessions) is { } game)
                {
                    games.Add(game);
                    continue;
                }
                foreach (var session in sessions)
                    session.IndexLibrary(view, token);
                foreach (
                    var child in children.OfType<DirectoryInfo>().Reverse().Where(child => CanVisit(child, sessions))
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

    private PlatformGame? Identify(InstallationDirectory directory, IStoreScanSession[] sessions)
    {
        var engine = engines.Select(probe => probe.Identify(directory)).FirstOrDefault(game => game is not null);
        var store = sessions
            .Select(session => session.Identify(directory, engine?.Installation))
            .FirstOrDefault(game => game is not null);
        var game = store ?? engine;
        if (game?.Installation is not { } evidence)
            return null;
        if (store is not null && engine?.Installation is { } detected)
            evidence = evidence with
            {
                Engine = detected.Engine,
                Rule = detected.Rule,
                Signals = evidence.Signals.Concat(detected.Signals).Distinct(StringComparer.Ordinal).ToArray(),
                Entries = evidence.Entries.Length > 0 ? evidence.Entries : detected.Entries,
            };
        var hints = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (
            var (provider, value) in sessions
                .Where(session => !string.Equals(session.Provider, evidence.Store, StringComparison.Ordinal))
                .Select(session => (session.Provider, Value: session.ReadHint(directory)))
                .Where(item => item.Value is not null)
        )
            hints.TryAdd(provider, value!);
        return game with { Installation = evidence with { Hints = hints.Count == 0 ? null : hints } };
    }

    private static bool CanVisit(DirectoryInfo child, IStoreScanSession[] sessions) =>
        !(OperatingSystem.IsLinux() && child.FullName is "/dev" or "/sys" or "/proc")
        && !Skips(sessions, child.FullName)
        && !InstallationDirectory.IsSkippedSegment(child.Name);

    // A selected subfolder of a known library inherits the same receipt and subtree ownership as a drive scan.
    private bool ClaimedByAncestor(DirectoryInfo start, IStoreScanSession[] sessions, CancellationToken token)
    {
        for (var child = start; child.Parent is { } parent; child = parent)
        {
            token.ThrowIfCancellationRequested();
            foreach (var session in sessions.Where(item => item.MayContainLibraryChild(child.Name)))
                session.IndexLibrary(new InstallationDirectory(parent.FullName), token);
        }
        for (DirectoryInfo? ancestor = start; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (Skips(sessions, ancestor.FullName))
                return true;
            if (
                ancestor != start
                && sessions.Any(session => session.Claims(ancestor.FullName))
                && Identify(new InstallationDirectory(ancestor.FullName), sessions) is not null
            )
                return true;
        }
        return false;
    }

    private static bool Skips(IStoreScanSession[] sessions, string path) =>
        sessions.Any(session => session.ShouldSkip(path)) && !sessions.Any(session => session.Claims(path));
}
