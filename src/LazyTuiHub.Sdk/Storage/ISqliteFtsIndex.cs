using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Sdk;

public interface ISqliteFtsIndex
{
    string TableName { get; }

    static string CreateTableSql(string pluginId, string tableName) =>
        $"CREATE VIRTUAL TABLE IF NOT EXISTS {DaoIdentifiers.Table(pluginId, tableName)} USING fts5(id UNINDEXED, account UNINDEXED, text)";

    void Index(SqliteConnection connection, SqliteTransaction transaction, string account, string id, string text);
    void Remove(SqliteConnection connection, SqliteTransaction transaction, string account, string id);

    IReadOnlyList<string> Search(
        string query,
        string account,
        IReadOnlyList<string>? allowed = null,
        IReadOnlyList<string>? excluded = null
    );
}
