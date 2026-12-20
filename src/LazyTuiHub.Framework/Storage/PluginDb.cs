using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Dao;
using LazyTuiHub.Sdk;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Framework;

public sealed class PluginDb(SqliteDatabase database, string pluginId, ResourceAccess access) : IPluginDb
{
    public string PluginId => pluginId;
    public string CurrentSpace => access.Space;

    public string Table(string logicalName) => DaoIdentifiers.Table(pluginId, logicalName);

    public string Index(string tableName, string indexName) => DaoIdentifiers.Index(pluginId, tableName, indexName);

    public SqliteFtsIndex Fts(string tableName) => new(database, pluginId, tableName);

    ISqliteFtsIndex IPluginDb.Fts(string tableName) => Fts(tableName);

    public string ResourceUriFor(string collection, string? itemId = null) =>
        itemId is null
            ? ResourceUri.InSpace(pluginId, access.Space, collection)
            : ResourceUri.InSpace(pluginId, access.Space, collection, itemId);

    public bool Allows(string collection, AccessMode mode, string? itemId = null) =>
        access.Allows(ResourceUriFor(collection, itemId), mode);

    public void Require(string collection, AccessMode mode, string? itemId = null) =>
        access.Require(ResourceUriFor(collection, itemId), mode);

    public CollectionReadScope ReadScope(string collection) => access.ReadScope(ResourceUriFor(collection));

    public string[]? ReadableChildren(string collection) => access.ReadableChildren(ResourceUriFor(collection));

    public object ReadableChildrenJson(string collection) =>
        ReadableChildren(collection) is { } ids ? JsonSerializer.Serialize(ids) : DBNull.Value;

    public object ExcludedChildrenJson(string collection) =>
        access.ExcludedChildren(ResourceUriFor(collection)) is { } ids ? JsonSerializer.Serialize(ids) : DBNull.Value;

    public SqliteConnection Open(string collection, AccessMode mode, string? itemId = null)
    {
        Require(collection, mode, itemId);
        return database.Open();
    }

    public SqliteConnection OpenScoped()
    {
        _ = access.Space;
        return database.Open();
    }

    public SqliteConnection OpenCrossSpace() => database.Open();

    public T Transaction<T>(
        string collection,
        AccessMode mode,
        Func<SqliteConnection, SqliteTransaction, T> work,
        string? itemId = null
    )
    {
        Require(collection, mode, itemId);
        return RunTransaction(work);
    }

    public void Transaction(
        string collection,
        AccessMode mode,
        Action<SqliteConnection, SqliteTransaction> work,
        string? itemId = null
    )
    {
        Require(collection, mode, itemId);
        RunTransaction(work);
    }

    public T TransactionScoped<T>(Func<SqliteConnection, SqliteTransaction, T> work)
    {
        _ = access.Space;
        return RunTransaction(work);
    }

    public void TransactionScoped(Action<SqliteConnection, SqliteTransaction> work)
    {
        _ = access.Space;
        RunTransaction(work);
    }

    public IdempotencyReceipt? TryReadReceipt(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string scope,
        string requestId,
        string? spaceId = null
    )
    {
        if (string.IsNullOrEmpty(requestId))
            return null;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT resource_id, payload_hash, created_at
            FROM _sys_receipts
            WHERE plugin_id = $plugin AND account_id = $account AND scope = $scope AND request_id = $request
            """;
        command.AddValue("$plugin", pluginId);
        command.AddValue("$account", spaceId ?? access.Space);
        command.AddValue("$scope", scope);
        command.AddValue("$request", requestId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new(reader.GetString(0), reader.GetString(1), reader.ReadUtc("created_at")) : null;
    }

    public void WriteReceipt(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string scope,
        string requestId,
        string resourceId,
        string payloadHash,
        string? spaceId = null
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(scope);
        ArgumentException.ThrowIfNullOrEmpty(requestId);
        ArgumentException.ThrowIfNullOrEmpty(resourceId);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO _sys_receipts(plugin_id, account_id, scope, request_id, resource_id, payload_hash, created_at)
            VALUES ($plugin, $account, $scope, $request, $resource, $hash, $created)
            """;
        command.AddValue("$plugin", pluginId);
        command.AddValue("$account", spaceId ?? access.Space);
        command.AddValue("$scope", scope);
        command.AddValue("$request", requestId);
        command.AddValue("$resource", resourceId);
        command.AddValue("$hash", payloadHash);
        command.AddValue("$created", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
    }

    private T RunTransaction<T>(Func<SqliteConnection, SqliteTransaction, T> work)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var result = work(connection, transaction);
        transaction.Commit();
        return result;
    }

    private void RunTransaction(Action<SqliteConnection, SqliteTransaction> work)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        work(connection, transaction);
        transaction.Commit();
    }
}
