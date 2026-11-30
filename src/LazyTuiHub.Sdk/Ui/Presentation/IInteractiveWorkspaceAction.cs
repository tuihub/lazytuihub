namespace LazyTuiHub.Sdk.Ui;

public interface IInteractiveWorkspaceAction
{
    Task<string> RunAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        Action<Uri> openBrowser,
        CancellationToken token
    );
}
