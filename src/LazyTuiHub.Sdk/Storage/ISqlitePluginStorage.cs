namespace LazyTuiHub.Sdk;

public interface ISqlitePluginStorage : IPluginStorage
{
    string DataDirectory { get; }
}
