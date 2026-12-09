using Avalonia.Data;

namespace AvaloniaUniversal.Sdk;

public sealed record UiText(string Id, BindingBase Text, TextMeaning Meaning = TextMeaning.Body) : UiNode(Id);
