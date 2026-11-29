namespace LazyTuiHub.Sdk.Ui;

public sealed record UiDetail(
    string Title,
    string Text,
    IReadOnlyList<UiAction>? Actions = null,
    string? CustomView = null
);
