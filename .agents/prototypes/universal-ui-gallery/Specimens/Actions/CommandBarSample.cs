using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Actions;

internal sealed partial class CommandBarSample : ObservableObject
{
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(InvokeCommand))]
    private bool canInvoke = true;

    [ObservableProperty]
    private string result = "等待执行 / Ready";

    private bool CanExecuteInvoke() => CanInvoke;

    [RelayCommand(CanExecute = nameof(CanExecuteInvoke))]
    private void Invoke(string? value) => Result = "CommandParameter: " + value;
}
