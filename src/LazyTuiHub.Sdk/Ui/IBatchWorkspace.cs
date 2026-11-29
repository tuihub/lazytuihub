namespace LazyTuiHub.Sdk.Ui;

public interface IBatchWorkspace
{
    Task<UiBatchResult> ApplyAsync(string action, IReadOnlyList<string> items, CancellationToken token);
}
