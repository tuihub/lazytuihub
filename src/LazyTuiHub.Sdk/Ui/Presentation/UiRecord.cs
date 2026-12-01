namespace LazyTuiHub.Sdk.Ui;

public sealed record UiRecord(
    string Id,
    string Title,
    string Text,
    IReadOnlyList<UiAction>? Actions = null,
    string? Icon = null,
    string? Attribution = null,
    bool? Connected = null,
    string? Status = null
);
