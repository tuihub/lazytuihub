using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Scaffolds;

internal sealed partial class PageScaffoldSample : ObservableObject
{
    public PageBodyLayout[] BodyLayouts { get; } = Enum.GetValues<PageBodyLayout>();
    public string[] Scopes { get; } = ["All 全部", "Active 活动", "Archived 归档"];
    public string[] Values { get; } = ["First 第一项", "Second 第二项", "Third 第三项"];

    [ObservableProperty]
    private PageBodyLayout bodyLayout = PageBodyLayout.Fill;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool isEmpty;

    [ObservableProperty]
    private bool showBanner = true;

    [ObservableProperty]
    private string query = "";

    [RelayCommand]
    private void Invoke() => ShowBanner = !ShowBanner;

    [RelayCommand]
    private void ShowContent() => IsEmpty = false;
}
