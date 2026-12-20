using System.Diagnostics.CodeAnalysis;

namespace LazyTuiHub.Sdk.Sqlite;

public static class SqlitePluginStorageExtensions
{
    public const string DefaultDatabaseFileName = "data.db";

    public static ISqlitePluginStorage RequireSqlite(this IPluginStorage storage)
    {
        ArgumentNullException.ThrowIfNull(storage);
        if (storage is ISqlitePluginStorage sqlite)
            return sqlite;
        throw new NotSupportedException($"Storage backend '{storage.Kind}' is not supported by SQLite helpers.");
    }

    public static string DatabasePath(this ISqlitePluginStorage storage, string fileName = DefaultDatabaseFileName)
    {
        ArgumentNullException.ThrowIfNull(storage);
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("Database file name must not be empty.", nameof(fileName));
        if (
            Path.IsPathRooted(fileName)
            || fileName.Contains(Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || fileName.Contains(Path.AltDirectorySeparatorChar, StringComparison.Ordinal)
            || fileName is "." or ".."
        )
            throw new ArgumentException(
                $"Database file name '{fileName}' must be a single file name inside the plugin data directory.",
                nameof(fileName)
            );

        var root = Path.GetFullPath(storage.DataDirectory);
        return Path.Combine(root, fileName);
    }

    public static PluginSqliteDatabase OpenDatabase(
        this ISqlitePluginStorage storage,
        string fileName = DefaultDatabaseFileName,
        bool foreignKeys = true
    ) => new(storage.DatabasePath(fileName), foreignKeys);

    public static PluginSqliteDatabase OpenDatabase(
        this IPluginStorage storage,
        string fileName = DefaultDatabaseFileName,
        bool foreignKeys = true
    ) => storage.RequireSqlite().OpenDatabase(fileName, foreignKeys);

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "Ownership transfers to registration via RegisterDisposable; failures dispose the database here."
    )]
    public static PluginSqliteDatabase AddSqliteDatabase(
        this PluginRegistration registration,
        IReadOnlyList<MigrationStep>? migrations = null,
        IReadOnlyList<RepeatableMigration>? repeatables = null,
        string fileName = DefaultDatabaseFileName,
        bool foreignKeys = true,
        bool backupBeforeMigrate = true
    )
    {
        ArgumentNullException.ThrowIfNull(registration);
        var database = registration.Storage.OpenDatabase(fileName, foreignKeys);
        try
        {
            if (migrations is { Count: > 0 } || repeatables is { Count: > 0 })
                database.Migrate(migrations ?? [], repeatables, backupBeforeMigrate);
            registration.RegisterDisposable(database);
            return database;
        }
        catch
        {
            database.Dispose();
            throw;
        }
    }
}
