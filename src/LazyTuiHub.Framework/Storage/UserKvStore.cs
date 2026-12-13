using LazyTuiHub.Dao;

namespace LazyTuiHub.Framework;

public sealed class UserKvStore(SqliteDatabase database, string pluginId, ResourceAccess access)
{
    private readonly SqliteKvStore store = new(database);

    public bool Allows(string resource, AccessMode mode) =>
        access.Allows(ResourceUri.InAccount(pluginId, access.Account, resource), mode);

    public void Put<T>(
        string collection,
        string key,
        T value,
        DateTimeOffset? expiresAt = null,
        DateTimeOffset? now = null,
        string? resource = null
    )
    {
        var account = access.Account;
        access.Require(ResourceUri.InAccount(pluginId, account, resource ?? collection), AccessMode.Write);
        store.Put(pluginId, account, collection, key, value, now ?? DateTimeOffset.UtcNow, expiresAt);
    }

    public StoredRecord<T>? Get<T>(
        string collection,
        string key,
        bool includeExpired = false,
        DateTimeOffset? now = null,
        string? resource = null
    )
    {
        var account = access.Account;
        access.Require(ResourceUri.InAccount(pluginId, account, resource ?? collection), AccessMode.Read);
        return store.Get<T>(pluginId, account, collection, key, now ?? DateTimeOffset.UtcNow, includeExpired);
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
        var account = access.Account;
        access.Require(ResourceUri.InAccount(pluginId, account, resource ?? collection), AccessMode.Read);
        return store.List<T>(
            pluginId,
            account,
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
        var account = access.Account;
        access.Require(ResourceUri.InAccount(pluginId, account, resource ?? collection), AccessMode.Write);
        return store.Keep(pluginId, account, collection, key);
    }

    public bool Delete(string collection, string key, string? resource = null)
    {
        var account = access.Account;
        access.Require(ResourceUri.InAccount(pluginId, account, resource ?? collection), AccessMode.Write);
        return store.Delete(pluginId, account, collection, key);
    }
}
