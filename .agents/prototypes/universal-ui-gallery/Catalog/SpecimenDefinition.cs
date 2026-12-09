namespace LazyTuiHub.UniversalUi.Gallery.Catalog;

internal sealed record SpecimenDefinition(
    string Id,
    string Group,
    string Title,
    string Summary,
    UniversalSymbol Symbol,
    Func<object> Create,
    string SourceStem
);
