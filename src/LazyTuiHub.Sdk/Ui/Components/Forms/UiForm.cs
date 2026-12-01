namespace LazyTuiHub.Sdk.Ui;

public sealed record UiForm(IReadOnlyList<UiField> Fields) : UiComponent;
