namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed record JournalDraft(string Date, string Space, IReadOnlyList<JournalActivityItem> Activities);
