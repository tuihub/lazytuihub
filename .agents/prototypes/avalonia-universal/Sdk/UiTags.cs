using System.Collections;
using System.Windows.Input;
using Avalonia.Data;

namespace AvaloniaUniversal.Sdk;

public sealed record UiTags(
    string Id,
    string Label,
    BindingBase Draft,
    IEnumerable Items,
    ICommand Add,
    ICommand Remove
) : UiNode(Id);
