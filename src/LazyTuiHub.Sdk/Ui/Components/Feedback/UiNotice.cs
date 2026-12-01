namespace LazyTuiHub.Sdk.Ui;

public sealed record UiNotice(
    string Title,
    string Message,
    UiNoticeTone Tone = UiNoticeTone.Information,
    UiAction? Action = null
) : UiComponent;
