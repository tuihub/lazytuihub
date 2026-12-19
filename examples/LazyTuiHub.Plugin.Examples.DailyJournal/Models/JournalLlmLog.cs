namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed record JournalLlmLog(
    string Date,
    string Model,
    bool UsedLlm,
    int ActivityCount,
    DateTimeOffset GeneratedAt
);
