using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed class DailyJournalGenerator(IWorkflowExecutor workflows, IWebEventBroadcaster? broadcaster)
{
    public async Task<JournalEntry> GenerateAsync(string? date, CancellationToken cancellationToken)
    {
        var dateKey = DailyJournalDates.ParseOrToday(date);
        var entries = await workflows.CollectAsync<JournalEntry>(
            DailyJournalPlugin.GenerateWorkflow,
            dateKey,
            cancellationToken
        );
        var entry =
            entries.Count > 0
                ? entries[^1]
                : throw new InvalidOperationException("Daily journal workflow produced no entry.");
        broadcaster?.Publish(PluginProject.Id, "journal.updated", new { date = entry.Date, usedLlm = entry.UsedLlm });
        return entry;
    }
}
