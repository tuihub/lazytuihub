namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed record JournalActivityItem(
    string Source,
    string Title,
    string Detail,
    string ResourceUri,
    DateTimeOffset? OccurredAt
);
