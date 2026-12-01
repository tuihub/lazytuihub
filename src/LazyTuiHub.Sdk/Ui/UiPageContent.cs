namespace LazyTuiHub.Sdk.Ui;

public sealed record UiPageContent(
    IReadOnlyList<UiItem> Items,
    string Empty,
    IReadOnlyList<UiAction>? Actions = null,
    IReadOnlyList<UiFilter>? Filters = null,
    string? Next = null,
    string? CustomView = null,
    IReadOnlyList<UiChoice>? SelectionActions = null,
    string? Presentation = null,
    UiChoice? EmptyAction = null,
    IReadOnlyList<UiChoice>? SettingsLinks = null,
    int? Total = null,
    IReadOnlyList<UiSection>? Sections = null,
    UiDocument? Document = null
);
