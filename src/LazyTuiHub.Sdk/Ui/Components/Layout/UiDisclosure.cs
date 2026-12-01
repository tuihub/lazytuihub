namespace LazyTuiHub.Sdk.Ui;

public sealed record UiDisclosure(string Title, IReadOnlyList<UiComponent> Children) : UiComponent
{
    protected override IEnumerable<UiComponent> NestedComponents() => Children;
}
