using System.Windows.Input;

namespace LazyTuiHub.UniversalUi;

public interface IToastService
{
    void Show(
        string message,
        ToastSeverity severity = ToastSeverity.Info,
        TimeSpan? duration = null,
        string? actionText = null,
        ICommand? actionCommand = null
    );
}
