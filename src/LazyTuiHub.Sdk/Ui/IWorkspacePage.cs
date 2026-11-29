namespace LazyTuiHub.Sdk.Ui;

public interface IWorkspacePage
{
    Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token);
    Task<UiDetail> InspectAsync(string item, CancellationToken token);
    Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    );
}
