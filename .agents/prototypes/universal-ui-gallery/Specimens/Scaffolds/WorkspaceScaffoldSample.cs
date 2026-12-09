using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Scaffolds;

internal sealed partial class WorkspaceScaffoldSample : ObservableObject
{
    private static readonly TimeSpan BusyPreviewDuration = TimeSpan.FromSeconds(2);
    private const double MasterWidth = 320;
    private const double DefaultInspectorWidth = 400;
    public double ContentMasterWidth => LayoutMode == WorkspaceLayoutMode.MasterDetail ? MasterWidth : double.NaN;
    public GridLength InspectorWidth =>
        LayoutMode == WorkspaceLayoutMode.MasterDetail ? GridLength.Star : new(DefaultInspectorWidth);
    public string[] Navigation { get; } = ["First 第一项", "Second 第二项", "Third 第三项"];
    public WorkspaceLayoutMode[] LayoutModes { get; } = Enum.GetValues<WorkspaceLayoutMode>();

    [
        ObservableProperty,
        NotifyPropertyChangedFor(nameof(ContentMasterWidth)),
        NotifyPropertyChangedFor(nameof(InspectorWidth))
    ]
    private WorkspaceLayoutMode layoutMode;

    [ObservableProperty]
    private string selectedNavigation = "First 第一项";

    [ObservableProperty]
    private bool isInspectorOpen;

    [ObservableProperty]
    private bool isDrawerOpen;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(CloseDrawerCommand))]
    private bool isBusy;

    [ObservableProperty]
    private string canvasDraft = "Canvas draft 主画布草稿";

    [ObservableProperty]
    private string inspectorDraft = "Inspector draft 检查器草稿";

    [ObservableProperty]
    private string drawerDraft = "Drawer draft 抽屉草稿";

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private string result = "Ready 就绪";

    [RelayCommand]
    private void Inspect() => IsInspectorOpen = true;

    [RelayCommand]
    private void OpenDrawer() => IsDrawerOpen = true;

    private bool CanClose() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanClose))]
    private void CloseDrawer() => IsDrawerOpen = false;

    [RelayCommand]
    private void Apply()
    {
        if (string.IsNullOrWhiteSpace(DrawerDraft))
        {
            ErrorMessage = "Enter a value 请输入内容";
            return;
        }
        ErrorMessage = null;
        Result = "Applied: " + DrawerDraft;
        IsDrawerOpen = false;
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
