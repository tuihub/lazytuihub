using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace LazyTuiHub.UniversalUi;

/// <summary>A normal menu item that can confirm a captured command target after its menu closes.</summary>
public sealed class ActionMenuItem : MenuItem
{
    public static readonly StyledProperty<Confirmation?> ConfirmationProperty =
        ActionButton.ConfirmationProperty.AddOwner<ActionMenuItem>();
    private bool confirming;

    protected override Type StyleKeyOverride => typeof(MenuItem);
    public Confirmation? Confirmation
    {
        get => GetValue(ConfirmationProperty);
        set => SetValue(ConfirmationProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ConfirmationProperty)
        {
            if (change.OldValue is Confirmation previous)
                LogicalChildren.Remove(previous);
            if (change.NewValue is Confirmation current)
                LogicalChildren.Add(current);
        }
    }

    protected override async void OnClick(RoutedEventArgs e)
    {
        if (Confirmation is not { } configuration)
        {
            base.OnClick(e);
            return;
        }
        if (e.Handled || confirming || global::LazyTuiHub.UniversalUi.Confirmation.FindOwner(this) is not { } owner)
            return;
        e.Handled = true;
        var command = Command;
        var parameter = CommandParameter;
        if (command is not null && !command.CanExecute(parameter))
            return;
        var request = configuration.Capture();
        confirming = true;
        try
        {
            var decision = await Dispatcher.UIThread.InvokeAsync(() => request.ShowAsync(owner));
            if (decision && (command is null || command.CanExecute(parameter)))
                command?.Execute(parameter);
        }
        finally
        {
            confirming = false;
        }
    }
}
