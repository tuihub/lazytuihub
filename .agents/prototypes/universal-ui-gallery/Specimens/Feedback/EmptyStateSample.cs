using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Feedback;

internal sealed partial class EmptyStateSample : ObservableObject
{
    [ObservableProperty]
    private string title = "没有内容 / No content";

    [ObservableProperty]
    private string description = "说明当前空状态及后续动作。Explain the empty state and available next steps.";

    [ObservableProperty]
    private string result = "Ready 就绪";

    [RelayCommand]
    private void Invoke(string? parameter) => Result = "Invoked: " + parameter;
}
