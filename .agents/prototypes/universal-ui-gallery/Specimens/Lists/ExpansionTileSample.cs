using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;

internal sealed partial class ExpansionTileSample : ObservableObject
{
    [ObservableProperty]
    private bool isEnabled = true;

    [ObservableProperty]
    private bool isExpanded = true;

    [ObservableProperty]
    private string draft = "展开与收起保留内容 / Content survives expansion.";
}
