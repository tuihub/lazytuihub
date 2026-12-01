namespace LazyTuiHub.Sdk.Ui;

public sealed record UiBreadcrumbs(IReadOnlyList<UiPageLink> Ancestors, string Current) : UiComponent;
