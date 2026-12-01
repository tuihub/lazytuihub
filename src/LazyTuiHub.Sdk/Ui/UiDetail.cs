namespace LazyTuiHub.Sdk.Ui;

public sealed record UiDetail(
    string Title,
    string Text,
    IReadOnlyList<UiAction>? Actions = null,
    string? CustomView = null,
    IReadOnlyList<UiBlock>? Blocks = null,
    IReadOnlyList<UiSection>? Sections = null,
    string? Link = null,
    UiByline? Byline = null,
    UiInspector? Inspector = null
);
