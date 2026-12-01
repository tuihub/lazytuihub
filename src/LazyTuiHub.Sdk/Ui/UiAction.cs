namespace LazyTuiHub.Sdk.Ui;

public sealed record UiAction(
    string Id,
    string Title,
    IReadOnlyList<UiField>? Fields = null,
    string? Icon = null,
    string? DataLossNotice = null,
    bool RetainDetail = false,
    string? Role = null,
    bool Enabled = true
);
