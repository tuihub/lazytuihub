using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Input;
using AvaloniaUniversal.Sdk;

namespace AvaloniaUniversal.Host;

internal sealed class ConfirmingCommand(
    UiAction specification,
    Window owner,
    Func<Window, ConfirmationRequest, Task<bool>> confirm
) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add => specification.Command.CanExecuteChanged += value;
        remove => specification.Command.CanExecuteChanged -= value;
    }

    public bool CanExecute(object? parameter) => specification.Command.CanExecute(parameter);

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
            return;
        var focused = owner.FocusManager?.GetFocusedElement() as Control;
        DialogWindow.Current = owner;
        try
        {
            if (await confirm(owner, specification.Confirmation!(parameter)) && CanExecute(parameter))
                specification.Command.Execute(parameter);
        }
        finally
        {
            DialogWindow.Current = null;
            if (focused is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
                focused.Focus();
            else
                owner.FocusManager?.TryMoveFocus(
                    NavigationDirection.Next,
                    new FindNextElementOptions { SearchRoot = owner }
                );
        }
    }
}
