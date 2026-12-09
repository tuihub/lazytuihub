using System.Collections;
using Avalonia.Controls.Templates;
using Avalonia.Data;

namespace AvaloniaUniversal.Sdk;

public sealed record UiList(
    string Id,
    string Label,
    IEnumerable Items,
    BindingBase SelectedItem,
    IDataTemplate? ItemTemplate = null
) : UiNode(Id);
