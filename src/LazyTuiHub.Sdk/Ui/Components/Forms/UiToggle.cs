namespace LazyTuiHub.Sdk.Ui;

public sealed record UiToggle(string Id, string Title, bool Value = false, bool Switch = false, bool Enabled = true)
    : UiComponent;
