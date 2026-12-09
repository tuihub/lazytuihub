using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;

internal sealed partial class SegmentedSelectorSample : ObservableObject
{
    public string[] Options { get; } = ["Compact 紧凑", "Comfortable 舒适", "Spacious 宽松"];

    [ObservableProperty]
    private string selectedOption = "Comfortable 舒适";

    [ObservableProperty]
    private int selectedIndex;

    [ObservableProperty]
    private bool isEnabled = true;

    [ObservableProperty]
    private bool secondEnabled = true;
}
