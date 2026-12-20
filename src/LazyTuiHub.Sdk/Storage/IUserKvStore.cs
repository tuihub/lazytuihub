using System.Diagnostics.CodeAnalysis;

namespace LazyTuiHub.Sdk;

public interface IUserKvStore
{
    bool Allows(string resource, AccessMode mode);

    void Put<T>(
        string collection,
        string key,
        T value,
        DateTimeOffset? expiresAt = null,
        DateTimeOffset? now = null,
        string? resource = null
    );

    [SuppressMessage(
        "Naming",
        "CA1716:Identifiers should not match keywords",
        Justification = "Matches the key-value store Put/Get/List/Keep/Delete contract."
    )]
    StoredRecord<T>? Get<T>(
        string collection,
        string key,
        bool includeExpired = false,
        DateTimeOffset? now = null,
        string? resource = null
    );

    IReadOnlyList<StoredRecord<T>> List<T>(
        string collection,
        string? keyPrefix = null,
        string? afterKey = null,
        int limit = int.MaxValue,
        bool includeExpired = false,
        DateTimeOffset? now = null,
        string? resource = null
    );

    bool Keep(string collection, string key, string? resource = null);
    bool Delete(string collection, string key, string? resource = null);
}
