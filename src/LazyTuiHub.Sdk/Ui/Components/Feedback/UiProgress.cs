namespace LazyTuiHub.Sdk.Ui;

public sealed record UiProgress(string Title, double? Fraction = null) : UiComponent;
