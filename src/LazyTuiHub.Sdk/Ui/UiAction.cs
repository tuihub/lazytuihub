namespace LazyTuiHub.Sdk.Ui;

public sealed record UiAction(
    string Id,
    string Title,
    IReadOnlyList<UiField>? Fields = null,
    string? Icon = null,
    string? DataLossNotice = null
);
