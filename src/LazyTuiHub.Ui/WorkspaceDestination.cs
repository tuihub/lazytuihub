using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

public sealed record WorkspaceDestination(
    string Id,
    string Title,
    string? Icon,
    Func<IWorkspacePage> Open,
    bool DisplayActionResult = false
);
