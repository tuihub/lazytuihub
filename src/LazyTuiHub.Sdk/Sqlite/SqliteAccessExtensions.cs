using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Sdk.Sqlite;

public static class SqliteAccessExtensions
{
    public static SqliteConnection Open(
        this PluginSqliteDatabase database,
        IPluginAccess access,
        string collection,
        AccessMode mode,
        string? itemId = null
    )
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(access);
        access.Require(collection, mode, itemId);
        return database.Open();
    }

    public static SqliteConnection OpenScoped(this PluginSqliteDatabase database, IPluginAccess access)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(access);
        _ = access.CurrentSpace;
        return database.Open();
    }

    public static T Transaction<T>(
        this PluginSqliteDatabase database,
        IPluginAccess access,
        string collection,
        AccessMode mode,
        Func<SqliteConnection, SqliteTransaction, T> work,
        string? itemId = null
    )
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(access);
        access.Require(collection, mode, itemId);
        return database.Transaction(work);
    }

    public static void Transaction(
        this PluginSqliteDatabase database,
        IPluginAccess access,
        string collection,
        AccessMode mode,
        Action<SqliteConnection, SqliteTransaction> work,
        string? itemId = null
    )
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(access);
        access.Require(collection, mode, itemId);
        database.Transaction(work);
    }

    public static T TransactionScoped<T>(
        this PluginSqliteDatabase database,
        IPluginAccess access,
        Func<SqliteConnection, SqliteTransaction, T> work
    )
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(access);
        _ = access.CurrentSpace;
        return database.Transaction(work);
    }

    public static void TransactionScoped(
        this PluginSqliteDatabase database,
        IPluginAccess access,
        Action<SqliteConnection, SqliteTransaction> work
    )
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(access);
        _ = access.CurrentSpace;
        database.Transaction(work);
    }
}
