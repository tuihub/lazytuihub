namespace LazyTuiHub.Sdk.Ui;

public sealed record UiCard(string Title, IReadOnlyList<UiComponent> Children) : UiComponent
{
    protected override IEnumerable<UiComponent> NestedComponents() => Children;
}
