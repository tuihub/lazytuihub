namespace LazyTuiHub.Plugin.TuiHub.Games;

public interface IStoreScanSession
{
    string Provider { get; }

    bool MayContainLibraryChild(string childDirectoryName);

    void IndexLibrary(InstallationDirectory directory, CancellationToken token);

    bool Claims(string fullPath);

    bool ShouldSkip(string fullPath);

    PlatformGame? Identify(InstallationDirectory directory, InstallationEvidence? detectedEngine);

    string? ReadHint(InstallationDirectory directory);
}
