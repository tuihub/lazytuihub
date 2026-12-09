using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;

internal sealed partial class ListTileSample : ObservableObject
{
    public string[] Items { get; } = ["First 第一项", "Second 第二项", "Third 第三项"];

    [ObservableProperty]
    private bool isEnabled = true;

    [ObservableProperty]
    private bool showLeading = true;

    [ObservableProperty]
    private string title = "条目标题 / Item title";

    [ObservableProperty]
    private string badge = "12";
}
