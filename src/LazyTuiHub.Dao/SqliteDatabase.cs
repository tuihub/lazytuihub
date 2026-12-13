using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Dao;

public sealed class SqliteDatabase : IDisposable
{
    private const int BusyTimeoutSeconds = 5;
    private readonly string connectionString;

    public string FullPath { get; }
    public string DirectoryPath { get; }
    public string PreMigrateBackupPath =>
        Path.Combine(DirectoryPath, Path.GetFileNameWithoutExtension(FullPath) + ".pre-migrate.db.bak");

    public SqliteDatabase(string filename)
    {
        FullPath = Path.GetFullPath(filename);
        DirectoryPath = Path.GetDirectoryName(FullPath)!;
        Directory.CreateDirectory(DirectoryPath);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = FullPath,
            ForeignKeys = false,
            Pooling = true,
            DefaultTimeout = BusyTimeoutSeconds,
        }.ToString();

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            PRAGMA busy_timeout = 5000;
            PRAGMA foreign_keys = OFF;
            CREATE TABLE IF NOT EXISTS _sys_migrations (
                owner_id TEXT NOT NULL,
                migration_id TEXT NOT NULL,
                checksum TEXT NOT NULL,
                applied_at TEXT NOT NULL,
                duration_ms INTEGER NOT NULL,
                PRIMARY KEY (owner_id, migration_id)
            );
            CREATE TABLE IF NOT EXISTS _sys_kv (
                plugin_id TEXT NOT NULL,
                account_id TEXT NOT NULL,
                collection TEXT NOT NULL,
                key TEXT NOT NULL,
                value_json TEXT NOT NULL,
                updated_at INTEGER NOT NULL,
                expires_at INTEGER,
                PRIMARY KEY (plugin_id, account_id, collection, key)
            );
            CREATE INDEX IF NOT EXISTS i_sys_kv__expiry
                ON _sys_kv(plugin_id, collection, expires_at)
                WHERE expires_at IS NOT NULL;
            CREATE TABLE IF NOT EXISTS _sys_receipts (
                plugin_id TEXT NOT NULL,
                account_id TEXT NOT NULL,
                scope TEXT NOT NULL,
                request_id TEXT NOT NULL,
                resource_id TEXT NOT NULL,
                payload_hash TEXT NOT NULL,
                created_at TEXT NOT NULL,
                PRIMARY KEY (plugin_id, account_id, scope, request_id)
            );
            CREATE TABLE IF NOT EXISTS _sys_retention (
                owner TEXT NOT NULL,
                collection TEXT NOT NULL,
                enabled INTEGER NOT NULL,
                last_cleaned TEXT,
                last_deleted INTEGER NOT NULL DEFAULT 0,
                last_error TEXT,
                PRIMARY KEY (owner, collection)
            );
            """;
        command.ExecuteNonQuery();
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(connectionString);
        try
        {
            connection.Open();
            using var pragma = connection.CreateCommand();
            pragma.CommandText = "PRAGMA synchronous = NORMAL;";
            pragma.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public void BackupTo(string destinationPath)
    {
        var fullDestination = Path.GetFullPath(destinationPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullDestination)!);
        var tempPath = $"{fullDestination}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var source = Open())
            using (
                var destination = new SqliteConnection(
                    new SqliteConnectionStringBuilder { DataSource = tempPath, Pooling = false }.ToString()
                )
            )
            {
                destination.Open();
                source.BackupDatabase(destination);
            }
            File.Move(tempPath, fullDestination, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
            throw;
        }
    }

    public void ClearPool()
    {
        using var handle = new SqliteConnection(connectionString);
        SqliteConnection.ClearPool(handle);
    }

    public void Dispose() => ClearPool();
}
