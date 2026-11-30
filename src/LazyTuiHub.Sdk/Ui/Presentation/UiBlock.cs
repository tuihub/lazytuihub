namespace LazyTuiHub.Sdk.Ui;

public sealed record UiBlock(string Kind, IReadOnlyList<UiRun> Runs, string? Image = null);
