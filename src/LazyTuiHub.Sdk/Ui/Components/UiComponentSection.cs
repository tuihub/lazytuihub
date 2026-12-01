namespace LazyTuiHub.Sdk.Ui;

public sealed record UiComponentSection(
    string Title,
    IReadOnlyList<UiComponent> Content,
    bool Horizontal = false,
    bool Resizable = false,
    IReadOnlyList<UiPageLink>? Links = null,
    string? Description = null,
    IReadOnlyList<UiComponent>? Controls = null,
    UiCode? Usage = null,
    string? Symbol = null,
    string? Family = null,
    IReadOnlyList<int>? Widths = null,
    int? StartWidth = null,
    bool ShowsSpacing = false,
    bool PreviewPanel = false
);
