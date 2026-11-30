namespace LazyTuiHub.Sdk.Ui;

public interface IWorkspaceLookup
{
    Task<IReadOnlyList<UiItem>> LookupAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    );
}
