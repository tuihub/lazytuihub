using System.Text.Json;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Dao;

public sealed class SqliteKvStore(SqliteDatabase database)
{
    private const string PluginParam = "$plugin";
    private const string AccountParam = "$account";
    private const string CollectionParam = "$collection";
    private const string KeyParam = "$key";
    private const string NowParam = "$now";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Put<T>(
        string pluginId,
        string accountId,
        string collection,
        string key,
        T value,
        DateTimeOffset now,
        DateTimeOffset? expiresAt = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentNullException.ThrowIfNull(accountId);
        DaoIdentifiers.ValidateLogicalName(collection, nameof(collection));
        ArgumentException.ThrowIfNullOrEmpty(key);

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO _sys_kv(plugin_id, account_id, collection, key, value_json, updated_at, expires_at)
            VALUES ($plugin, $account, $collection, $key, $value, $updated, $expires)
            ON CONFLICT(plugin_id, account_id, collection, key) DO UPDATE SET
                value_json = excluded.value_json,
                updated_at = excluded.updated_at,
                expires_at = excluded.expires_at
            """;
        command.AddValue(PluginParam, pluginId);
        command.AddValue(AccountParam, accountId);
        command.AddValue(CollectionParam, collection);
        command.AddValue(KeyParam, key);
        command.AddValue("$value", JsonSerializer.Serialize(value, Json));
        command.AddValue("$updated", now.ToUnixTimeMilliseconds());
        command.AddValue("$expires", expiresAt?.ToUnixTimeMilliseconds());
        command.ExecuteNonQuery();
    }

    public StoredRecord<T>? Get<T>(
        string pluginId,
        string accountId,
        string collection,
        string key,
        DateTimeOffset now,
        bool includeExpired = false
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentNullException.ThrowIfNull(accountId);
        DaoIdentifiers.ValidateLogicalName(collection, nameof(collection));
        ArgumentException.ThrowIfNullOrEmpty(key);

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT key, value_json, expires_at
            FROM _sys_kv
            WHERE plugin_id = $plugin
              AND account_id = $account
              AND collection = $collection
              AND key = $key
              AND ($all OR expires_at IS NULL OR expires_at > $now)
            """;
        command.AddValue(PluginParam, pluginId);
        command.AddValue(AccountParam, accountId);
        command.AddValue(CollectionParam, collection);
        command.AddValue(KeyParam, key);
        command.AddValue("$all", includeExpired);
        command.AddValue(NowParam, now.ToUnixTimeMilliseconds());
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadRecord<T>(reader) : null;
    }

    public IReadOnlyList<StoredRecord<T>> List<T>(
        string pluginId,
        string accountId,
        string collection,
        DateTimeOffset now,
        string? keyPrefix = null,
        string? afterKey = null,
        int limit = int.MaxValue,
        bool includeExpired = false
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentNullException.ThrowIfNull(accountId);
        DaoIdentifiers.ValidateLogicalName(collection, nameof(collection));
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        if (limit == 0)
            return [];

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT key, value_json, expires_at
            FROM _sys_kv
            WHERE plugin_id = $plugin
              AND account_id = $account
              AND collection = $collection
              AND ($prefix IS NULL OR (key >= $prefix AND substr(key, 1, length($prefix)) = $prefix))
              AND ($after IS NULL OR key > $after)
              AND ($all OR expires_at IS NULL OR expires_at > $now)
            ORDER BY key
            LIMIT $limit
            """;
        command.AddValue(PluginParam, pluginId);
        command.AddValue(AccountParam, accountId);
        command.AddValue(CollectionParam, collection);
        command.AddValue("$prefix", string.IsNullOrEmpty(keyPrefix) ? null : keyPrefix);
        command.AddValue("$after", afterKey);
        command.AddValue("$all", includeExpired);
        command.AddValue(NowParam, now.ToUnixTimeMilliseconds());
        command.AddValue("$limit", limit);
        using var reader = command.ExecuteReader();
        var items = new List<StoredRecord<T>>();
        while (reader.Read())
            items.Add(ReadRecord<T>(reader));
        return items;
    }

    public bool Keep(string pluginId, string accountId, string collection, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentNullException.ThrowIfNull(accountId);
        DaoIdentifiers.ValidateLogicalName(collection, nameof(collection));
        ArgumentException.ThrowIfNullOrEmpty(key);

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE _sys_kv
            SET expires_at = NULL
            WHERE plugin_id = $plugin AND account_id = $account AND collection = $collection AND key = $key
            """;
        command.AddValue(PluginParam, pluginId);
        command.AddValue(AccountParam, accountId);
        command.AddValue(CollectionParam, collection);
        command.AddValue(KeyParam, key);
        return command.ExecuteNonQuery() == 1;
    }

    public bool Delete(string pluginId, string accountId, string collection, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentNullException.ThrowIfNull(accountId);
        DaoIdentifiers.ValidateLogicalName(collection, nameof(collection));
        ArgumentException.ThrowIfNullOrEmpty(key);

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM _sys_kv
            WHERE plugin_id = $plugin AND account_id = $account AND collection = $collection AND key = $key
            """;
        command.AddValue(PluginParam, pluginId);
        command.AddValue(AccountParam, accountId);
        command.AddValue(CollectionParam, collection);
        command.AddValue(KeyParam, key);
        return command.ExecuteNonQuery() == 1;
    }

    public int DeleteExpired(string pluginId, string collection, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        DaoIdentifiers.ValidateLogicalName(collection, nameof(collection));

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM _sys_kv
            WHERE plugin_id = $plugin
              AND collection = $collection
              AND expires_at IS NOT NULL
              AND expires_at <= $now
            """;
        command.AddValue(PluginParam, pluginId);
        command.AddValue(CollectionParam, collection);
        command.AddValue(NowParam, now.ToUnixTimeMilliseconds());
        return command.ExecuteNonQuery();
    }

    private static StoredRecord<T> ReadRecord<T>(System.Data.Common.DbDataReader reader) =>
        new(
            reader.GetString(0),
            JsonSerializer.Deserialize<T>(reader.GetString(1), Json)!,
            reader.ReadInt64OrNull("expires_at") is { } expiresAt
                ? DateTimeOffset.FromUnixTimeMilliseconds(expiresAt)
                : null
        );
}
