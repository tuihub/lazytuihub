namespace LazyTuiHub.Sdk.Ui;

public sealed record UiButton(UiAction Action, bool Prominent = false, bool IconOnly = false) : UiComponent;
