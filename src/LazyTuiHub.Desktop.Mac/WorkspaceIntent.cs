namespace LazyTuiHub.Desktop.Mac;

internal sealed record WorkspaceIntent(
    string Surface,
    string Kind,
    string Key,
    string Value,
    bool Append,
    string[] Selected,
    Dictionary<string, string> Fields
);
