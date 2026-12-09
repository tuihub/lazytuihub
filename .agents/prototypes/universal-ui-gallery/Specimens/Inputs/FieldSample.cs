using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Inputs;

internal sealed partial class FieldSample : ObservableObject
{
    [ObservableProperty]
    private bool isEnabled = true;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ErrorText))]
    private bool showError;

    [ObservableProperty]
    private bool showAccessory = true;

    [ObservableProperty]
    private string label = "名称 Name";

    [ObservableProperty]
    private string description = "说明与输入关联 / Supporting information stays associated with the editor.";

    [ObservableProperty]
    private string value = "示例 Value";
    public string? ErrorText => ShowError ? "请输入名称 / Enter a name." : null;

    [RelayCommand]
    private void Reset() => Value = "示例 Value";
}
