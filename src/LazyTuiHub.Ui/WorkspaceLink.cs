namespace LazyTuiHub.Ui;

public sealed record WorkspaceLink(
    string Id,
    string Title,
    string? Icon,
    IReadOnlyList<LazyTuiHub.Sdk.Ui.UiFilter>? Groups = null
);
