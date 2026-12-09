using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Feedback;

internal sealed partial class ToastHostSample : ObservableObject, IDisposable
{
    public void Dispose() => Service.Dispose();

    public ToastService Service { get; } = new();
    public ToastSeverity[] Severities { get; } = Enum.GetValues<ToastSeverity>();

    [ObservableProperty]
    private ToastSeverity severity;

    [ObservableProperty]
    private bool persistent;

    [ObservableProperty]
    private bool includeAction = true;

    [ObservableProperty]
    private string message = "操作已完成 / Operation completed.";

    [ObservableProperty]
    private string result = "Ready 就绪";

    [RelayCommand]
    private void Show() =>
        Service.Show(
            Message,
            Severity,
            Persistent ? Timeout.InfiniteTimeSpan : null,
            IncludeAction ? "Action 操作" : null,
            IncludeAction ? InvokeCommand : null
        );

    [RelayCommand]
    private void Invoke() => Result = "Toast action invoked 通知动作已执行";
}
