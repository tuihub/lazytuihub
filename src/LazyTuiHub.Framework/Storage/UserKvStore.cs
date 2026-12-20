using LazyTuiHub.Dao;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class UserKvStore(SqliteDatabase database, string pluginId, ResourceAccess access) : IUserKvStore
{
    private readonly SqliteKvStore store = new(database);

    public bool Allows(string resource, AccessMode mode) =>
        access.Allows(ResourceUri.InSpace(pluginId, access.Space, resource), mode);

    public void Put<T>(
        string collection,
        string key,
        T value,
        DateTimeOffset? expiresAt = null,
        DateTimeOffset? now = null,
        string? resource = null
    )
    {
        var space = access.Space;
        access.Require(ResourceUri.InSpace(pluginId, space, resource ?? collection), AccessMode.Write);
        store.Put(pluginId, space, collection, key, value, now ?? DateTimeOffset.UtcNow, expiresAt);
    }

    public StoredRecord<T>? Get<T>(
        string collection,
        string key,
        bool includeExpired = false,
        DateTimeOffset? now = null,
        string? resource = null
    )
    {
        var space = access.Space;
        access.Require(ResourceUri.InSpace(pluginId, space, resource ?? collection), AccessMode.Read);
        return store.Get<T>(pluginId, space, collection, key, now ?? DateTimeOffset.UtcNow, includeExpired);
    }

    public IReadOnlyList<StoredRecord<T>> List<T>(
        string collection,
        string? keyPrefix = null,
        string? afterKey = null,
        int limit = int.MaxValue,
        bool includeExpired = false,
        DateTimeOffset? now = null,
        string? resource = null
    )
    {
        var space = access.Space;
        access.Require(ResourceUri.InSpace(pluginId, space, resource ?? collection), AccessMode.Read);
        return store.List<T>(
            pluginId,
            space,
            collection,
            now ?? DateTimeOffset.UtcNow,
            keyPrefix,
            afterKey,
            limit,
            includeExpired
        );
    }

    public bool Keep(string collection, string key, string? resource = null)
    {
        var space = access.Space;
        access.Require(ResourceUri.InSpace(pluginId, space, resource ?? collection), AccessMode.Write);
        return store.Keep(pluginId, space, collection, key);
    }

    public bool Delete(string collection, string key, string? resource = null)
    {
        var space = access.Space;
        access.Require(ResourceUri.InSpace(pluginId, space, resource ?? collection), AccessMode.Write);
        return store.Delete(pluginId, space, collection, key);
    }
}
