using Avalonia.Controls;

namespace AvaloniaUniversal.Sdk;

public sealed record UiContent(string Id, Func<Control> Create) : UiNode(Id);
