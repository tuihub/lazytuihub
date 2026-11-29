namespace LazyTuiHub.Sdk.Ui;

public interface IObservableWorkspace
{
    IAsyncEnumerable<IReadOnlyList<UiItem>> ObserveAsync(UiQuery query, CancellationToken token);
}
