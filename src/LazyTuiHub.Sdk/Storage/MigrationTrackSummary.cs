namespace LazyTuiHub.Sdk;

public sealed record MigrationTrackSummary(
    string OwnerId,
    int AppliedCount,
    string LatestMigrationId,
    DateTimeOffset? LastAppliedAt
);
