using System.Windows.Input;

namespace LazyTuiHub.Tests.UniversalUi;

internal sealed class RecordingCommand : ICommand
{
    private bool enabled = true;
    internal List<object?> Parameters { get; } = [];

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => enabled;

    public void Execute(object? parameter) => Parameters.Add(parameter);

    internal void SetEnabled(bool value)
    {
        enabled = value;
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
