namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class FolderScanner : IInstallationScanner
{
    public string Id => "folder";
    public string Name => "Game folder";
    public string Description => "Import each immediate subfolder as a game.";

    public InstallationScan Scan(string root, CancellationToken token)
    {
        var result = new List<PlatformGame>();
        foreach (var folder in Directory.EnumerateDirectories(root))
        {
            token.ThrowIfCancellationRequested();
            var name = Path.GetFileName(folder);
            result.Add(new(folder, name, "Installed", folder));
        }
        return new(result, []);
    }
}
