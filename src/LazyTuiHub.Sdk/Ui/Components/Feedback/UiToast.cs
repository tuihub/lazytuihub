namespace LazyTuiHub.Sdk.Ui;

public sealed record UiToast(string Message, UiAction? Retry = null) : UiComponent;
