using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Feedback;

internal sealed partial class ProgressIndicatorSample : ObservableObject
{
    [ObservableProperty]
    private double value = 0.4;

    [ObservableProperty]
    private bool isIndeterminate;
}
