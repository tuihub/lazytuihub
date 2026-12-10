using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Actions;

internal sealed partial class CommandBarSample : ObservableObject
{
    private const double NarrowContainerWidth = 240;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(InvokeCommand))]
    private bool canInvoke = true;

    [ObservableProperty]
    private bool autoOverflow = true;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PreviewWidth))]
    private bool narrowPreview;

    [ObservableProperty]
    private string result = "等待执行 / Ready";

    public double PreviewWidth => NarrowPreview ? NarrowContainerWidth : double.NaN;

    private bool CanExecuteInvoke() => CanInvoke;

    [RelayCommand(CanExecute = nameof(CanExecuteInvoke))]
    private void Invoke(string? value) => Result = "CommandParameter: " + value;
}
