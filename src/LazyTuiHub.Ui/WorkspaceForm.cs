using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

public sealed record WorkspaceForm(
    long Id,
    UiAction Action,
    string Item,
    IReadOnlyList<UiItem>? Candidates = null,
    bool Searching = false
);
