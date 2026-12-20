using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class SqlitePluginStorage(string dataDirectory) : ISqlitePluginStorage
{
    public PluginStorageKind Kind => PluginStorageKind.Sqlite;
    public string DataDirectory { get; } = Path.GetFullPath(dataDirectory);
}
