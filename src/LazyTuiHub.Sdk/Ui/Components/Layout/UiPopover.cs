namespace LazyTuiHub.Sdk.Ui;

public sealed record UiPopover(string Title, IReadOnlyList<UiComponent> Children) : UiComponent
{
    protected override IEnumerable<UiComponent> NestedComponents() => Children;
}
