using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Sdk.Sqlite;

public sealed class SqliteKvStore
{
    private const string ScopeParam = "$scope";
    private const string CollectionParam = "$collection";
    private const string KeyParam = "$key";
    private const string NowParam = "$now";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly PluginSqliteDatabase database;

    public SqliteKvStore(PluginSqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        this.database = database;
        EnsureTable();
    }

    public SqliteSpaceKvStore Scoped(ResourceNode rootNode) => new(this, rootNode);

    public void Put<T>(
        string collection,
        string key,
        T value,
        string scope = "",
        DateTimeOffset? expiresAt = null,
        DateTimeOffset? now = null
    )
    {
        using var connection = database.Open();
        PutCore(connection, transaction: null, collection, key, value, scope, expiresAt, now ?? DateTimeOffset.UtcNow);
    }

    [SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Instance invocation guarantees the backing _kv table has been initialized on this database."
    )]
    [SuppressMessage(
        "Minor Code Smell",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Instance invocation guarantees the backing _kv table has been initialized on this database."
    )]
    public void Put<T>(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string collection,
        string key,
        T value,
        string scope = "",
        DateTimeOffset? expiresAt = null,
        DateTimeOffset? now = null
    )
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);
        PutCore(connection, transaction, collection, key, value, scope, expiresAt, now ?? DateTimeOffset.UtcNow);
    }

    [SuppressMessage(
        "Naming",
        "CA1716:Identifiers should not match keywords",
        Justification = "Matches the key-value store Put/Get/List/Keep/Delete contract."
    )]
    public StoredRecord<T>? Get<T>(
        string collection,
        string key,
        string scope = "",
        bool includeExpired = false,
        DateTimeOffset? now = null
    )
    {
        ArgumentNullException.ThrowIfNull(scope);
        SqliteIdentifier.Validate(collection, nameof(collection));
        ArgumentException.ThrowIfNullOrEmpty(key);

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT key, value_json, expires_at
            FROM _kv
            WHERE scope = $scope
              AND collection = $collection
              AND key = $key
              AND ($all OR expires_at IS NULL OR expires_at > $now)
            """;
        command.AddValues(
            (ScopeParam, scope),
            (CollectionParam, collection),
            (KeyParam, key),
            ("$all", includeExpired),
            (NowParam, (now ?? DateTimeOffset.UtcNow).ToUnixTimeMilliseconds())
        );
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadRecord<T>(reader) : null;
    }

    public IReadOnlyList<StoredRecord<T>> List<T>(
        string collection,
        string scope = "",
        string? keyPrefix = null,
        string? afterKey = null,
        int limit = int.MaxValue,
        bool includeExpired = false,
        DateTimeOffset? now = null
    )
    {
        ArgumentNullException.ThrowIfNull(scope);
        SqliteIdentifier.Validate(collection, nameof(collection));
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        if (limit == 0)
            return [];

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT key, value_json, expires_at
            FROM _kv
            WHERE scope = $scope
              AND collection = $collection
              AND ($prefix IS NULL OR (key >= $prefix AND substr(key, 1, length($prefix)) = $prefix))
              AND ($after IS NULL OR key > $after)
              AND ($all OR expires_at IS NULL OR expires_at > $now)
            ORDER BY key
            LIMIT $limit
            """;
        command.AddValues(
            (ScopeParam, scope),
            (CollectionParam, collection),
            ("$prefix", string.IsNullOrEmpty(keyPrefix) ? null : keyPrefix),
            ("$after", afterKey),
            ("$all", includeExpired),
            (NowParam, (now ?? DateTimeOffset.UtcNow).ToUnixTimeMilliseconds()),
            ("$limit", limit)
        );
        using var reader = command.ExecuteReader();
        var items = new List<StoredRecord<T>>();
        while (reader.Read())
            items.Add(ReadRecord<T>(reader));
        return items;
    }

    public bool Keep(string collection, string key, string scope = "")
    {
        ArgumentNullException.ThrowIfNull(scope);
        SqliteIdentifier.Validate(collection, nameof(collection));
        ArgumentException.ThrowIfNullOrEmpty(key);

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE _kv
            SET expires_at = NULL
            WHERE scope = $scope AND collection = $collection AND key = $key
            """;
        command.AddValues((ScopeParam, scope), (CollectionParam, collection), (KeyParam, key));
        return command.ExecuteNonQuery() == 1;
    }

    public bool Delete(string collection, string key, string scope = "")
    {
        ArgumentNullException.ThrowIfNull(scope);
        SqliteIdentifier.Validate(collection, nameof(collection));
        ArgumentException.ThrowIfNullOrEmpty(key);

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM _kv
            WHERE scope = $scope AND collection = $collection AND key = $key
            """;
        command.AddValues((ScopeParam, scope), (CollectionParam, collection), (KeyParam, key));
        return command.ExecuteNonQuery() == 1;
    }

    public int DeleteExpired(string collection, DateTimeOffset? now = null)
    {
        SqliteIdentifier.Validate(collection, nameof(collection));

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM _kv
            WHERE collection = $collection
              AND expires_at IS NOT NULL
              AND expires_at <= $now
            """;
        command.AddValues(
            (CollectionParam, collection),
            (NowParam, (now ?? DateTimeOffset.UtcNow).ToUnixTimeMilliseconds())
        );
        return command.ExecuteNonQuery();
    }

    private void EnsureTable()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS _kv (
                scope TEXT NOT NULL,
                collection TEXT NOT NULL,
                key TEXT NOT NULL,
                value_json TEXT NOT NULL,
                updated_at INTEGER NOT NULL,
                expires_at INTEGER,
                PRIMARY KEY (scope, collection, key)
            );
            CREATE INDEX IF NOT EXISTS i_kv__expiry
                ON _kv(collection, expires_at)
                WHERE expires_at IS NOT NULL;
            """;
        command.ExecuteNonQuery();
    }

    private static void PutCore<T>(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string collection,
        string key,
        T value,
        string scope,
        DateTimeOffset? expiresAt,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(scope);
        SqliteIdentifier.Validate(collection, nameof(collection));
        ArgumentException.ThrowIfNullOrEmpty(key);

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO _kv(scope, collection, key, value_json, updated_at, expires_at)
            VALUES ($scope, $collection, $key, $value, $updated, $expires)
            ON CONFLICT(scope, collection, key) DO UPDATE SET
                value_json = excluded.value_json,
                updated_at = excluded.updated_at,
                expires_at = excluded.expires_at
            """;
        command.AddValues(
            (ScopeParam, scope),
            (CollectionParam, collection),
            (KeyParam, key),
            ("$value", JsonSerializer.Serialize(value, Json)),
            ("$updated", now.ToUnixTimeMilliseconds()),
            ("$expires", expiresAt?.ToUnixTimeMilliseconds())
        );
        command.ExecuteNonQuery();
    }

    private static StoredRecord<T> ReadRecord<T>(DbDataReader reader) =>
        new(
            reader.GetString(0),
            JsonSerializer.Deserialize<T>(reader.GetString(1), Json)!,
            reader.ReadInt64OrNull("expires_at") is { } expiresAt
                ? DateTimeOffset.FromUnixTimeMilliseconds(expiresAt)
                : null
        );
}
