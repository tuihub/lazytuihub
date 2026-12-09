using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Scaffolds;

internal sealed partial class DrawerFormScaffoldSample : ObservableObject
{
    private static readonly TimeSpan BusyPreviewDuration = TimeSpan.FromSeconds(2);

    [ObservableProperty]
    private bool isOpen;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(CloseCommand))]
    private bool isBusy;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ErrorMessage))]
    private bool showError;

    [ObservableProperty]
    private string name = "示例 Draft";

    [ObservableProperty]
    private string description = "Description 说明";

    [ObservableProperty]
    private bool includeDetails;

    [ObservableProperty]
    private string? nameError;

    [ObservableProperty]
    private string result = "Ready 就绪";
    public string? ErrorMessage => ShowError ? "Submission failed. Draft is preserved. 提交失败，保留草稿。" : null;

    [RelayCommand]
    private void Open() => IsOpen = true;

    private bool CanClose() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanClose))]
    private void Close() => IsOpen = false;

    [RelayCommand]
    private void Submit()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            NameError = "Enter a name 请输入名称";
            return;
        }
        NameError = null;
        Result = "Applied: " + Name;
        IsOpen = false;
    }

    [RelayCommand]
    private async Task BusyPreviewAsync()
    {
        IsBusy = true;
        try
        {
            await Task.Delay(BusyPreviewDuration);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
