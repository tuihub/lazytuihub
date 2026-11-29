using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

internal sealed record WorkspaceDestination(string Id, string Title, string? Icon, Func<IWorkspacePage> Open);
