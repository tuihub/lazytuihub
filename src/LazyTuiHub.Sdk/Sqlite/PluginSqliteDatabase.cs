using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Sdk.Sqlite;

public sealed class PluginSqliteDatabase : IDisposable
{
    private const int BusyTimeoutSeconds = 5;
    private readonly string connectionString;

    public string FullPath { get; }
    public string DirectoryPath { get; }
    public string PreMigrateBackupPath =>
        Path.Combine(DirectoryPath, Path.GetFileNameWithoutExtension(FullPath) + ".pre-migrate.db.bak");

    public PluginSqliteDatabase(string filename, bool foreignKeys = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);
        FullPath = Path.GetFullPath(filename);
        DirectoryPath = Path.GetDirectoryName(FullPath)!;
        Directory.CreateDirectory(DirectoryPath);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = FullPath,
            ForeignKeys = foreignKeys,
            Pooling = true,
            DefaultTimeout = BusyTimeoutSeconds,
        }.ToString();

        using var connection = Open();
        using var command = connection.CreateCommand();
        if (foreignKeys)
        {
            command.CommandText = """
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA busy_timeout = 5000;
                PRAGMA foreign_keys = ON;
                """;
        }
        else
        {
            command.CommandText = """
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA busy_timeout = 5000;
                PRAGMA foreign_keys = OFF;
                """;
        }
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

    public T Transaction<T>(Func<SqliteConnection, SqliteTransaction, T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var result = work(connection, transaction);
        transaction.Commit();
        return result;
    }

    public void Transaction(Action<SqliteConnection, SqliteTransaction> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        work(connection, transaction);
        transaction.Commit();
    }

    public void Migrate(
        IReadOnlyList<MigrationStep> steps,
        IReadOnlyList<RepeatableMigration>? repeatables = null,
        bool backupBeforeMigrate = true
    ) => new SqliteSchemaMigrator(this).Migrate(steps, repeatables, backupBeforeMigrate);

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
