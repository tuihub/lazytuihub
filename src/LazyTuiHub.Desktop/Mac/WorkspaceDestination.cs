using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Desktop.Mac;

internal sealed record WorkspaceDestination(string Id, string Title, string? Icon, Func<IWorkspacePage> Open);
