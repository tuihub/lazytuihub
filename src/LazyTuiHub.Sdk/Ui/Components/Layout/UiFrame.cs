namespace LazyTuiHub.Sdk.Ui;

public sealed record UiFrame(UiComponent Content, UiAlignment Alignment = UiAlignment.Leading, double Padding = 0)
    : UiComponent
{
    protected override IEnumerable<UiComponent> NestedComponents() => [Content];
}
