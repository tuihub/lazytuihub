using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Actions;

internal sealed partial class ConfirmationSample : ObservableObject
{
    public string[] Targets { get; } = ["First target 第一目标", "Second target 第二目标"];
    public ConfirmationButton[] Buttons { get; } = Enum.GetValues<ConfirmationButton>();

    [ObservableProperty]
    private string selectedTarget = "First target 第一目标";

    [ObservableProperty]
    private ConfirmationButton initialButton = ConfirmationButton.Cancel;

    [ObservableProperty]
    private ConfirmationButton defaultButton;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(InvokeCommand))]
    private bool canInvoke = true;

    [ObservableProperty]
    private string result = "No command invoked 尚未执行命令";

    private bool CanExecuteInvoke() => CanInvoke;

    [RelayCommand(CanExecute = nameof(CanExecuteInvoke))]
    private void Invoke(string? target) => Result = "Confirmed parameter: " + target;
}
