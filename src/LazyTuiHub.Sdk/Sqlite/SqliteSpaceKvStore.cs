using System.Diagnostics.CodeAnalysis;

namespace LazyTuiHub.Sdk.Sqlite;

public sealed class SqliteSpaceKvStore(SqliteKvStore store, ResourceNode rootNode)
{
    public bool Allows(string resource, AccessMode mode) => rootNode.Child(resource).Allows(mode);

    public void Put<T>(
        string collection,
        string key,
        T value,
        DateTimeOffset? expiresAt = null,
        DateTimeOffset? now = null,
        string? resource = null
    )
    {
        var space = rootNode.CurrentSpace;
        rootNode.Child(resource ?? collection).Require(AccessMode.Write);
        store.Put(collection, key, value, space, expiresAt, now);
    }

    [SuppressMessage(
        "Naming",
        "CA1716:Identifiers should not match keywords",
        Justification = "Matches the key-value store Put/Get/List/Keep/Delete contract."
    )]
    public StoredRecord<T>? Get<T>(
        string collection,
        string key,
        bool includeExpired = false,
        DateTimeOffset? now = null,
        string? resource = null
    )
    {
        var space = rootNode.CurrentSpace;
        rootNode.Child(resource ?? collection).Require(AccessMode.Read);
        return store.Get<T>(collection, key, space, includeExpired, now);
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
        var space = rootNode.CurrentSpace;
        rootNode.Child(resource ?? collection).Require(AccessMode.Read);
        return store.List<T>(collection, space, keyPrefix, afterKey, limit, includeExpired, now);
    }

    public bool Keep(string collection, string key, string? resource = null)
    {
        var space = rootNode.CurrentSpace;
        rootNode.Child(resource ?? collection).Require(AccessMode.Write);
        return store.Keep(collection, key, space);
    }

    public bool Delete(string collection, string key, string? resource = null)
    {
        var space = rootNode.CurrentSpace;
        rootNode.Child(resource ?? collection).Require(AccessMode.Write);
        return store.Delete(collection, key, space);
    }

    public int DeleteExpired(string collection, DateTimeOffset? now = null) => store.DeleteExpired(collection, now);
}
