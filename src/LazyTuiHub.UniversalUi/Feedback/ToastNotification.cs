using System.Windows.Input;
using Avalonia;

namespace LazyTuiHub.UniversalUi;

public sealed class ToastNotification : AvaloniaObject
{
    public static readonly DirectProperty<ToastNotification, bool> IsOpenProperty = AvaloniaProperty.RegisterDirect<
        ToastNotification,
        bool
    >(nameof(IsOpen), notice => notice.IsOpen);
    private bool isOpen = true;

    internal ToastNotification(string message, ToastSeverity severity, string? actionText, ICommand? actionCommand)
    {
        Message = message;
        Severity = severity;
        ActionText = actionText;
        ActionCommand = actionCommand;
    }

    public string Message { get; }
    public ToastSeverity Severity { get; }
    public string? ActionText { get; }
    public ICommand? ActionCommand { get; }
    public bool IsOpen
    {
        get => isOpen;
        internal set => SetAndRaise(IsOpenProperty, ref isOpen, value);
    }
}
