using LazyTuiHub.Dao;

namespace LazyTuiHub.Framework;

public sealed class PluginStorage(SqliteDatabase database, string pluginId, ResourceAccess access)
{
    public PluginDb Db { get; } = new(database, pluginId, access);
    public UserKvStore UserKv { get; } = new(database, pluginId, access);
    public PluginKvStore PluginKv { get; } = new(database, pluginId);
}
