namespace LazyTuiHub.Sdk.Ui;

public sealed record UiWorkspacePane(string Key, string Title, bool ShowsNavigation = false) : UiComponent;
