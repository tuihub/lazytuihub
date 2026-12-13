namespace LazyTuiHub.Plugins;

public sealed record RetentionRecord(
    string Owner,
    string Collection,
    bool Enabled,
    DateTimeOffset? LastCleaned,
    int LastDeleted,
    string? LastError
);
