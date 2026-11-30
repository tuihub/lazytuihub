using LazyTuiHub.Framework;
using LazyTuiHub.Operations;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Desktop;

internal sealed class RetentionSettings(RetentionRuntime retention, ResourceAccess access) : IWorkspacePage
{
    private static string Id(RetentionRecord record) => record.Owner + "/" + record.Table.Name;

    public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        access.Require(ResourceUri.SystemControl("operations"), AccessMode.Write);
        var tables = retention
            .List()
            .Select(view => new UiRecord(
                Id(view.Saved),
                view.Saved.Table.Name,
                string.Join(" · ", new[] { view.Saved.Owner, view.State, view.Reason }.Where(s => s is not null)),
                [view.Saved.Enabled ? new("pause", "Pause") : new("resume", "Resume")],
                "tablecells"
            ))
            .ToArray();
        return Task.FromResult(
            new UiPageContent(
                [],
                "No tables have scheduled cleanup.",
                tables.Length > 0
                    ? [new("clean", "Clean Expired Records", DataLossNotice: DaoOperations.CleanupNotice)]
                    : [],
                Sections: tables.Length == 0 ? [] : [new("Scheduled cleanup", tables)]
            )
        );
    }

    public Task<UiDetail> InspectAsync(string item, CancellationToken token) =>
        throw new NotSupportedException("Retention actions belong to each table.");

    public Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        access.Require(ResourceUri.SystemControl("operations"), AccessMode.Write);
        if (action is "clean")
        {
            var results = retention.Clean(DateTimeOffset.UtcNow, token);
            return Task.FromResult(
                string.Join(Environment.NewLine, results.Select(r => $"{r.Saved.Table.Name} · {r.Reason ?? r.State}"))
            );
        }
        var table = retention.List().Select(r => r.Saved).Single(r => Id(r).Equals(item, StringComparison.Ordinal));
        retention.SetEnabled(table.Owner, table.Table, action is "resume");
        return Task.FromResult(action is "resume" ? "Scheduled cleanup resumed." : "Scheduled cleanup paused.");
    }
}
