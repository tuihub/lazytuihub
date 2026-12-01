namespace LazyTuiHub.Sdk.Ui;

public sealed record UiText(string Text, UiTextStyle Style = UiTextStyle.Body, string? Symbol = null) : UiComponent;
