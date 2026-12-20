using LazyTuiHub.Sdk.Sqlite;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Dao;

public sealed class SqliteDatabase(string filename) : IDisposable
{
    private readonly PluginSqliteDatabase inner = new(filename, foreignKeys: false);

    public string FullPath => inner.FullPath;
    public string DirectoryPath => inner.DirectoryPath;
    public string PreMigrateBackupPath => inner.PreMigrateBackupPath;

    internal PluginSqliteDatabase Inner => inner;

    public SqliteConnection Open() => inner.Open();

    public void BackupTo(string destinationPath) => inner.BackupTo(destinationPath);

    public void ClearPool() => inner.ClearPool();

    public void Dispose() => inner.Dispose();
}
