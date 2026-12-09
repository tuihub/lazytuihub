using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Actions;

internal sealed partial class ActionButtonSample : ObservableObject
{
    public ActionRole[] Roles { get; } = Enum.GetValues<ActionRole>();
    public ActionEmphasis[] Emphases { get; } = Enum.GetValues<ActionEmphasis>();

    [ObservableProperty]
    private ActionRole role;

    [ObservableProperty]
    private ActionEmphasis emphasis;

    [ObservableProperty]
    private bool isEnabled = true;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(InvokeCommand))]
    private bool canInvoke = true;

    [ObservableProperty]
    private string parameter = "sample 参数";

    [ObservableProperty]
    private string result = "等待执行 / Ready";

    private bool CanExecuteInvoke() => CanInvoke;

    [RelayCommand(CanExecute = nameof(CanExecuteInvoke))]
    private void Invoke(string? value) => Result = "CommandParameter: " + value;
}
