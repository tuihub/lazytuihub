using System.Globalization;
using LazyTuiHub.Dao;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

internal sealed class RetentionCatalog(SqliteDatabase database)
{
    public void Observe(string owner, string collection)
    {
        DaoIdentifiers.ValidateLogicalName(collection, nameof(collection));
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO _sys_retention(owner, collection, enabled)
            VALUES ($owner, $collection, 1)
            ON CONFLICT(owner, collection) DO NOTHING
            """;
        command.AddValue("$owner", owner);
        command.AddValue("$collection", collection);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<RetentionRecord> Read()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT owner, collection, enabled, last_cleaned, last_deleted, last_error
            FROM _sys_retention
            ORDER BY owner, collection
            """;
        using var reader = command.ExecuteReader();
        var result = new List<RetentionRecord>();
        while (reader.Read())
            result.Add(
                new(
                    reader.GetString(reader.GetOrdinal("owner")),
                    reader.GetString(reader.GetOrdinal("collection")),
                    reader.GetBoolean(reader.GetOrdinal("enabled")),
                    reader.ReadUtcOrNull("last_cleaned"),
                    reader.GetInt32(reader.GetOrdinal("last_deleted")),
                    reader.ReadStringOrNull("last_error")
                )
            );
        return result;
    }

    public void SetEnabled(string owner, string collection, bool enabled)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            "UPDATE _sys_retention SET enabled = $enabled WHERE owner = $owner AND collection = $collection";
        command.AddValue("$enabled", enabled);
        command.AddValue("$owner", owner);
        command.AddValue("$collection", collection);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException("Unknown retention target.");
    }

    public void Result(RetentionRecord record, DateTimeOffset time, int deleted, string? error)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE _sys_retention
            SET last_cleaned = $time, last_deleted = $deleted, last_error = $error
            WHERE owner = $owner AND collection = $collection
            """;
        command.AddValue("$time", time.ToString("O", CultureInfo.InvariantCulture));
        command.AddValue("$deleted", deleted);
        command.AddValue("$error", error);
        command.AddValue("$owner", record.Owner);
        command.AddValue("$collection", record.Collection);
        command.ExecuteNonQuery();
    }
}
