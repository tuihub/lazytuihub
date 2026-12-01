namespace LazyTuiHub.Sdk.Ui;

public sealed record UiTable(
    string Id,
    string Title,
    IReadOnlyList<UiTableColumn> Columns,
    IReadOnlyList<UiTableRow> Rows,
    string? Selection = null
) : UiComponent;
