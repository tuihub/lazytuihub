using LazyTuiHub.Interaction;

namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed class DailyJournalOperations(DailyJournalStore store, DailyJournalGenerator generator)
{
    [Capability("Configure the node-local OpenRouter API key and optional model")]
    public object ConfigureOpenRouter(SecretInput apiKey, string? model = null)
    {
        var settings = store.ConfigureOpenRouter(apiKey.Read(), model);
        return new
        {
            configured = !string.IsNullOrWhiteSpace(settings.ApiKey),
            model = settings.Model,
            baseUrl = settings.BaseUrl,
        };
    }

    [Capability("Generate or refresh a daily journal entry (YYYY-MM-DD, defaults to today UTC)")]
    public Task<JournalEntry> Generate(string? date = null, CancellationToken cancellationToken = default) =>
        generator.GenerateAsync(date, cancellationToken);

    [Capability("List daily journal entries visible in the current data space")]
    public IReadOnlyList<JournalEntry> List() => store.ListVisible();

    [Capability(
        "Delete exported Markdown files for the current data space",
        DataLossNotice = "Deletes exported Markdown files on disk; stored journal entries remain in SQLite."
    )]
    public object PurgeExports() => new { deletedFiles = store.PurgeExports() };
}
