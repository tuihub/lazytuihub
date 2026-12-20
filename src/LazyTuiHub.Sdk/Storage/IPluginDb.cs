using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Sdk;

public interface IPluginDb
{
    string PluginId { get; }
    string CurrentSpace { get; }

    string Table(string logicalName);
    string Index(string tableName, string indexName);
    ISqliteFtsIndex Fts(string tableName);

    string ResourceUriFor(string collection, string? itemId = null);
    bool Allows(string collection, AccessMode mode, string? itemId = null);
    void Require(string collection, AccessMode mode, string? itemId = null);
    CollectionReadScope ReadScope(string collection);
    string[]? ReadableChildren(string collection);
    object ReadableChildrenJson(string collection);
    object ExcludedChildrenJson(string collection);

    SqliteConnection Open(string collection, AccessMode mode, string? itemId = null);
    SqliteConnection OpenScoped();
    SqliteConnection OpenCrossSpace();

    T Transaction<T>(
        string collection,
        AccessMode mode,
        Func<SqliteConnection, SqliteTransaction, T> work,
        string? itemId = null
    );

    void Transaction(
        string collection,
        AccessMode mode,
        Action<SqliteConnection, SqliteTransaction> work,
        string? itemId = null
    );

    T TransactionScoped<T>(Func<SqliteConnection, SqliteTransaction, T> work);
    void TransactionScoped(Action<SqliteConnection, SqliteTransaction> work);

    IdempotencyReceipt? TryReadReceipt(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string scope,
        string requestId,
        string? spaceId = null
    );

    void WriteReceipt(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string scope,
        string requestId,
        string resourceId,
        string payloadHash,
        string? spaceId = null
    );
}
