namespace LazyTuiHub.Sdk.Ui;

public sealed record UiField(string Id, string Title, bool Secret = false, string? Value = null);
