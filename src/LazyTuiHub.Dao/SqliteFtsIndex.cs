using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Dao;

[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "FTS5 table names are validated ASCII identifiers produced by DaoIdentifiers; runtime inputs are parameterized."
)]
[SuppressMessage(
    "Major Code Smell",
    "S2077:Formatting SQL queries is security-sensitive",
    Justification = "DaoIdentifiers enforces strict ASCII prefixes and logical names; all queries and values are bound parameters."
)]
public sealed class SqliteFtsIndex(SqliteDatabase database, string pluginId, string tableName)
{
    public string TableName { get; } = DaoIdentifiers.Table(pluginId, tableName);

    public static string CreateTableSql(string pluginId, string tableName) =>
        $"CREATE VIRTUAL TABLE IF NOT EXISTS {DaoIdentifiers.Table(pluginId, tableName)} USING fts5(id UNINDEXED, account UNINDEXED, text)";

    public void Index(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string account,
        string id,
        string text
    )
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            $"DELETE FROM {TableName} WHERE account = $account AND id = $id; INSERT INTO {TableName}(id, account, text) VALUES ($id, $account, $text)";
        command.AddValue("$account", account);
        command.AddValue("$id", id);
        command.AddValue("$text", text);
        command.ExecuteNonQuery();
    }

    public void Remove(SqliteConnection connection, SqliteTransaction transaction, string account, string id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"DELETE FROM {TableName} WHERE account = $account AND id = $id";
        command.AddValue("$account", account);
        command.AddValue("$id", id);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<string> Search(
        string query,
        string account,
        IReadOnlyList<string>? allowed = null,
        IReadOnlyList<string>? excluded = null
    )
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT id FROM {TableName}
            WHERE {TableName} MATCH $query
              AND account = $account
              AND ($allowed IS NULL OR id IN (SELECT value FROM json_each($allowed)))
              AND ($excluded IS NULL OR id NOT IN (SELECT value FROM json_each($excluded)))
            ORDER BY rank, id
            """;
        command.AddValue("$account", account);
        command.AddValue("$allowed", allowed is null ? null : JsonSerializer.Serialize(allowed));
        command.AddValue("$excluded", excluded is null ? null : JsonSerializer.Serialize(excluded));
        command.AddValue("$query", query);
        using var reader = command.ExecuteReader();
        var keys = new List<string>();
        while (reader.Read())
            keys.Add(reader.GetString(0));
        return keys;
    }

    public static bool IsAvailable(SqliteDatabase database)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DROP TABLE IF EXISTS temp.dao_fts5_probe;
            CREATE VIRTUAL TABLE temp.dao_fts5_probe USING fts5(value);
            DROP TABLE temp.dao_fts5_probe;
            """;
        try
        {
            command.ExecuteNonQuery();
            return true;
        }
        catch (DbException)
        {
            return false;
        }
    }
}
