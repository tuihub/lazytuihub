using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;

internal sealed partial class CardSample : ObservableObject
{
    [ObservableProperty]
    private bool isEnabled = true;

    [ObservableProperty]
    private string title = "内容分组 / Related content";
}
