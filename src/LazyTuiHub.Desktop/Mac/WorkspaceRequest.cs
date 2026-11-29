namespace LazyTuiHub.Desktop.Mac;

internal sealed record WorkspaceRequest(
    string Kind,
    string Page,
    string Cursor,
    string Item,
    string Action,
    Dictionary<string, string> Fields,
    string[] Selected
);
