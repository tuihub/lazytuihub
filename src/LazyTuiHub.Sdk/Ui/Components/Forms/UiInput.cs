namespace LazyTuiHub.Sdk.Ui;

public sealed record UiInput(UiField Field, string? Error = null, bool Live = false, bool Enabled = true) : UiComponent;
