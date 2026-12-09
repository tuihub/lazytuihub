namespace AvaloniaUniversal.Sdk;

public sealed record UiActions(string Id, IReadOnlyList<UiAction> Items) : UiNode(Id);
