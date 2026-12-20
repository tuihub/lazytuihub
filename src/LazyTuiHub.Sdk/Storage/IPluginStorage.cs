namespace LazyTuiHub.Sdk;

public interface IPluginStorage
{
    IPluginDb Db { get; }
    IUserKvStore UserKv { get; }
    IPluginKvStore PluginKv { get; }
}
