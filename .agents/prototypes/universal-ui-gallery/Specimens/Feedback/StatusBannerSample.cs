using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Feedback;

internal sealed partial class StatusBannerSample : ObservableObject
{
    public StatusSeverity[] Severities { get; } = Enum.GetValues<StatusSeverity>();

    [ObservableProperty]
    private StatusSeverity severity;

    [ObservableProperty]
    private bool isOpen = true;

    [ObservableProperty]
    private bool isClosable = true;

    [ObservableProperty]
    private string title = "状态标题 / Status title";

    [ObservableProperty]
    private string message = "驻留的非模态消息 / Persistent nonmodal information.";

    [ObservableProperty]
    private string result = "Ready 就绪";

    [RelayCommand]
    private void Invoke(string? parameter) => Result = "Action parameter: " + parameter;
}
