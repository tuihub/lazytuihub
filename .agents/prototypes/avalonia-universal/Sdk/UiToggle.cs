using Avalonia.Data;

namespace AvaloniaUniversal.Sdk;

public sealed record UiToggle(string Id, string Label, BindingBase Value) : UiNode(Id);
