namespace LazyTuiHub.Sdk.Ui;

public sealed record UiGroup(
    string Title,
    IReadOnlyList<UiComponent> Children,
    UiArrangement Arrangement = UiArrangement.Stack
) : UiComponent
{
    protected override IEnumerable<UiComponent> NestedComponents() => Children;
}
