using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Sdk.Sqlite;

public static class SqliteAccessExtensions
{
    public static SqliteConnection Open(this PluginSqliteDatabase database, ResourceNode node, AccessMode mode)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(node);
        node.Require(mode);
        return database.Open();
    }

    public static SqliteConnection OpenScoped(this PluginSqliteDatabase database, ResourceNode node)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(node);
        _ = node.CurrentSpace;
        return database.Open();
    }

    public static T Transaction<T>(
        this PluginSqliteDatabase database,
        ResourceNode node,
        AccessMode mode,
        Func<SqliteConnection, SqliteTransaction, T> work
    )
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(node);
        node.Require(mode);
        return database.Transaction(work);
    }

    public static void Transaction(
        this PluginSqliteDatabase database,
        ResourceNode node,
        AccessMode mode,
        Action<SqliteConnection, SqliteTransaction> work
    )
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(node);
        node.Require(mode);
        database.Transaction(work);
    }

    public static T TransactionScoped<T>(
        this PluginSqliteDatabase database,
        ResourceNode node,
        Func<SqliteConnection, SqliteTransaction, T> work
    )
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(node);
        _ = node.CurrentSpace;
        return database.Transaction(work);
    }

    public static void TransactionScoped(
        this PluginSqliteDatabase database,
        ResourceNode node,
        Action<SqliteConnection, SqliteTransaction> work
    )
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(node);
        _ = node.CurrentSpace;
        database.Transaction(work);
    }
}
