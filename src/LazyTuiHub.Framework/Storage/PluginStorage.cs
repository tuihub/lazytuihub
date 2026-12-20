using LazyTuiHub.Dao;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class PluginStorage(SqliteDatabase database, string pluginId, ResourceAccess access) : IPluginStorage
{
    public PluginDb Db { get; } = new(database, pluginId, access);
    public UserKvStore UserKv { get; } = new(database, pluginId, access);
    public PluginKvStore PluginKv { get; } = new(database, pluginId);

    IPluginDb IPluginStorage.Db => Db;
    IUserKvStore IPluginStorage.UserKv => UserKv;
    IPluginKvStore IPluginStorage.PluginKv => PluginKv;
}
