namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed record SummarizedJournalDraft(
    string Date,
    string Space,
    string Title,
    string Summary,
    string Model,
    bool UsedLlm,
    IReadOnlyList<JournalActivityItem> Activities
);
