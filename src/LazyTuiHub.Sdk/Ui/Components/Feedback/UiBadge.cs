namespace LazyTuiHub.Sdk.Ui;

public sealed record UiBadge(string Text, string? Symbol = null, UiTextStyle Tone = UiTextStyle.Caption) : UiComponent;
