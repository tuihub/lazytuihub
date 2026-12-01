namespace LazyTuiHub.Sdk.Ui;

public sealed record UiChoice(
    string Id,
    string Title,
    string? Icon = null,
    int? Count = null,
    IReadOnlyList<UiChoice>? Commands = null,
    string? CopyValue = null,
    string? Section = null,
    string? Family = null
);
