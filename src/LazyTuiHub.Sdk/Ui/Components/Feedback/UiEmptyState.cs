namespace LazyTuiHub.Sdk.Ui;

public sealed record UiEmptyState(
    string Title,
    string Description,
    string Symbol,
    UiAction? Action = null,
    UiAction? SecondaryAction = null
) : UiComponent;
