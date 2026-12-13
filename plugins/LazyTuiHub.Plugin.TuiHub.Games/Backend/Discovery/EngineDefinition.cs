namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record EngineDefinition(
    string Id,
    string Name,
    EngineLayout[] Layouts,
    string[]? IgnoreEntries = null,
    string[]? GenericStems = null,
    string[]? StripStemSuffixes = null
);
