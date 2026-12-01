namespace LazyTuiHub.Sdk.Ui;

public sealed record UiWindowLink(string Title, string Key, string? InitialAction = null) : UiComponent;
