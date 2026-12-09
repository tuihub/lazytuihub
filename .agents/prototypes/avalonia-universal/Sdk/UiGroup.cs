namespace AvaloniaUniversal.Sdk;

public sealed record UiGroup(string Id, string Title, IReadOnlyList<UiNode> Content) : UiNode(Id);
