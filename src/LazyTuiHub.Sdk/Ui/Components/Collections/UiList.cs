namespace LazyTuiHub.Sdk.Ui;

public sealed record UiList(
    string Id,
    string Title,
    IReadOnlyList<UiItem> Items,
    IReadOnlyList<string> Selected,
    bool Multiple = false
) : UiComponent;
