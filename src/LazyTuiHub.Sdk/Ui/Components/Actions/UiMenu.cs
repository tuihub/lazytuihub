namespace LazyTuiHub.Sdk.Ui;

public sealed record UiMenu(string Title, IReadOnlyList<UiAction> Actions, UiComponent? Target = null) : UiComponent
{
    protected override IEnumerable<UiComponent> NestedComponents() => Target is null ? [] : [Target];
}
