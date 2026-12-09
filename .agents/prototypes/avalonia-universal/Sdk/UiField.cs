using System.Windows.Input;
using Avalonia.Data;

namespace AvaloniaUniversal.Sdk;

public sealed record UiField(
    string Id,
    string Label,
    BindingBase Value,
    FieldMeaning Meaning = FieldMeaning.Text,
    ICommand? Clear = null,
    ICommand? Submit = null
) : UiNode(Id);
