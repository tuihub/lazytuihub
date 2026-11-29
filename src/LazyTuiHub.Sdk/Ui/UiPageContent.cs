namespace LazyTuiHub.Sdk.Ui;

public sealed record UiPageContent(
    IReadOnlyList<UiItem> Items,
    string Empty,
    IReadOnlyList<UiAction>? Actions = null,
    IReadOnlyList<UiFilter>? Filters = null,
    string? Next = null,
    string? CustomView = null,
    IReadOnlyList<UiChoice>? SelectionActions = null
);
