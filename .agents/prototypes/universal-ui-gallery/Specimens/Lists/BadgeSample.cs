using CommunityToolkit.Mvvm.ComponentModel;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;

internal sealed partial class BadgeSample : ObservableObject
{
    [ObservableProperty]
    private string label = "Connected 已连接";
}
