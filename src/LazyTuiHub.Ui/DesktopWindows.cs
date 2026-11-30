namespace LazyTuiHub.Ui;

public sealed record DesktopWindows(string Location, Func<string, WorkspaceRouter> Open);
