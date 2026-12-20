namespace LazyTuiHub.Sdk;

public sealed record DeclaredPage(
    string Id,
    string Title,
    string? Icon = null,
    int Order = 0,
    IReadOnlyDictionary<string, string>? LocalizedTitles = null
);
