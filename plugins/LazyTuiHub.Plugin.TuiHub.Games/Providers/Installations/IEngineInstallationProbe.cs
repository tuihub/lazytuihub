namespace LazyTuiHub.Plugin.TuiHub.Games;

public interface IEngineInstallationProbe
{
    int Order => 0;

    PlatformGame? Identify(InstallationDirectory directory);
}
