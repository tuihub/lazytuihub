namespace LazyTuiHub.Sdk.Ui;

public sealed record UiFilter(
    string Id,
    string Title,
    IReadOnlyList<UiChoice> Choices,
    bool Sidebar = false,
    string? TitleForSources = null,
    UiChoice? AddSource = null
);
