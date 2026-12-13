namespace LazyTuiHub.Dao;

public sealed record MigrationTrackSummary(
    string OwnerId,
    int AppliedCount,
    string LatestMigrationId,
    DateTimeOffset? LastAppliedAt
);
