using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;

internal sealed partial class RemoteImageSample : ObservableObject
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Source))]
    private bool showFailure;
    public string Source =>
        ShowFailure
            ? "avares://LazyTuiHub.UniversalUi.Gallery/Assets/missing.png"
            : "avares://LazyTuiHub.UniversalUi.Gallery/Assets/inspection.png";
}
