namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed record JournalEntry(
    string Date,
    string Title,
    string Summary,
    string Model,
    bool UsedLlm,
    IReadOnlyList<JournalActivityItem> Activities,
    DateTimeOffset UpdatedAt,
    string ResourceUri
);
