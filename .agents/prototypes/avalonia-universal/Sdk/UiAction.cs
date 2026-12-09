using System.Windows.Input;

namespace AvaloniaUniversal.Sdk;

public sealed record UiAction(
    string Id,
    string Label,
    ICommand Command,
    ActionMeaning Meaning = ActionMeaning.Invoke,
    object? Parameter = null,
    Func<object?, ConfirmationRequest>? Confirmation = null
);
