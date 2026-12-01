namespace LazyTuiHub.Sdk.Ui;

public sealed record UiActionGroup(UiAction? Primary, UiAction? Frequent, IReadOnlyList<UiAction> More) : UiComponent;
