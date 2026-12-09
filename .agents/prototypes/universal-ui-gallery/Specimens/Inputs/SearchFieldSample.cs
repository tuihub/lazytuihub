using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Inputs;

internal sealed partial class SearchFieldSample : ObservableObject
{
    [ObservableProperty]
    private string query = "Search 搜索";

    [ObservableProperty]
    private string scope = "Components 组件";

    [ObservableProperty]
    private string clearLabel = "Clear search text 清空搜索词";

    [ObservableProperty]
    private bool isEnabled = true;

    [ObservableProperty]
    private bool isReadOnly;
}
