namespace LazyTuiHub.Dao;

public sealed class RepeatableMigration
{
    public RepeatableMigration(string id, string sql)
    {
        MigrationStep.ValidateId(id, nameof(id));
        if (string.IsNullOrWhiteSpace(sql))
            throw new ArgumentException("Repeatable migration SQL must not be empty.", nameof(sql));
        Id = id;
        Sql = sql;
        Checksum = MigrationStep.ComputeChecksum(sql);
    }

    public string Id { get; }
    public string StorageId => MigrationStep.RepeatablePrefix + Id;
    public string Sql { get; }
    public string Checksum { get; }
}
