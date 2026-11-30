namespace LazyTuiHub.Sdk.Ui;

public interface IWorkspacePage
{
    bool SearchesCollection => false;
    IReadOnlyList<UiFilter> Navigation => [];
    async Task<UiActionResult> ExecuteAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    ) => new(await InvokeAsync(action, item, fields, token));
    Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token);
    Task<UiDetail> InspectAsync(string item, CancellationToken token);
    Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    );
}
