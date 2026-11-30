namespace LazyTuiHub.Sdk.Ui;

public sealed record UiShelf(
    string? Artwork,
    string Sources,
    long? Minutes,
    DateTimeOffset? LastPlayed,
    string? Release,
    IReadOnlyList<string>? Aliases = null,
    IReadOnlyList<UiChoice>? Categories = null,
    string? Detection = null,
    bool NeedsMatch = false
);
