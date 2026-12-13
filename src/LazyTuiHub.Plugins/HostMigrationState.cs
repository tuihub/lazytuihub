namespace LazyTuiHub.Plugins;

public readonly record struct HostMigrationState(bool HadExistingMigrations, bool BackupTaken);
