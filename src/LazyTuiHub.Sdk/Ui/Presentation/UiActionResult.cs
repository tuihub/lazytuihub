namespace LazyTuiHub.Sdk.Ui;

public sealed record UiActionResult(
    string Notice,
    IReadOnlyDictionary<string, string>? Filters = null,
    string? SelectItem = null
);
