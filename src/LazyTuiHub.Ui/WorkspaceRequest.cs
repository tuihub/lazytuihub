namespace LazyTuiHub.Ui;

public sealed record WorkspaceRequest(
    string Kind,
    string Page,
    string Cursor,
    string Item,
    string Action,
    IReadOnlyDictionary<string, string> Fields,
    IReadOnlyList<string> Selected
);
