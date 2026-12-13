namespace LazyTuiHub.Plugin.TuiHub.Games;

public interface IStoreInstallationProbe
{
    int Order => 0;

    string Provider { get; }

    IStoreScanSession BeginScan();
}
