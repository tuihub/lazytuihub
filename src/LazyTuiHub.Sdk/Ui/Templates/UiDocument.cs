namespace LazyTuiHub.Sdk.Ui;

public sealed record UiDocument(
    string Title,
    string Summary,
    IReadOnlyList<UiComponentSection> Sections,
    UiBreadcrumbs? Breadcrumbs = null,
    string? Contract = null,
    UiPagination? Pagination = null,
    UiPageLink? Reset = null,
    bool Cards = false
);
