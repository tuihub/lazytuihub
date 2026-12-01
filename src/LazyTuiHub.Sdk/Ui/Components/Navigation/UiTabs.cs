namespace LazyTuiHub.Sdk.Ui;

public sealed record UiTabs(
    string Id,
    string Title,
    IReadOnlyList<UiTab> Tabs,
    string? Selected = null,
    UiTabStyle Style = UiTabStyle.Panels
) : UiComponent
{
    protected override IEnumerable<UiComponent> NestedComponents() => Tabs.SelectMany(tab => tab.Content);
}
