namespace LazyTuiHub.Plugin.TuiHub.Games;

public interface IInstallationScanner
{
    string Id { get; }
    string Name { get; }
    string Description { get; }
    InstallationScan Scan(string root, CancellationToken token);
}
