using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;

internal sealed partial class AspectRatioBoxSample : ObservableObject
{
    [ObservableProperty]
    private double ratio = 0.6666666666666666;
}
