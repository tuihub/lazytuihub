namespace LazyTuiHub.Sdk.Ui;

public sealed record UiItem(
    string Id,
    string Title,
    string Subtitle = "",
    double? Progress = null,
    UiByline? Byline = null,
    UiShelf? Shelf = null
);
