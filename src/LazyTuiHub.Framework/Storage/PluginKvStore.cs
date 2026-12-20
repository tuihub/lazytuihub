using LazyTuiHub.Dao;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class PluginKvStore(SqliteDatabase database, string pluginId) : IPluginKvStore
{
    private readonly SqliteKvStore store = new(database);

    public void Put<T>(
        string collection,
        string key,
        T value,
        DateTimeOffset? expiresAt = null,
        DateTimeOffset? now = null
    ) => store.Put(pluginId, string.Empty, collection, key, value, now ?? DateTimeOffset.UtcNow, expiresAt);

    public StoredRecord<T>? Get<T>(
        string collection,
        string key,
        bool includeExpired = false,
        DateTimeOffset? now = null
    ) => store.Get<T>(pluginId, string.Empty, collection, key, now ?? DateTimeOffset.UtcNow, includeExpired);

    public IReadOnlyList<StoredRecord<T>> List<T>(
        string collection,
        string? keyPrefix = null,
        string? afterKey = null,
        int limit = int.MaxValue,
        bool includeExpired = false,
        DateTimeOffset? now = null
    ) =>
        store.List<T>(
            pluginId,
            string.Empty,
            collection,
            now ?? DateTimeOffset.UtcNow,
            keyPrefix,
            afterKey,
            limit,
            includeExpired
        );

    public bool Keep(string collection, string key) => store.Keep(pluginId, string.Empty, collection, key);

    public bool Delete(string collection, string key) => store.Delete(pluginId, string.Empty, collection, key);
}
