namespace LazyTuiHub.Sdk.Ui;

public sealed record UiTab(string Id, string Title, IReadOnlyList<UiComponent> Content);
