using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;

internal sealed partial class InteractiveCardSample : ObservableObject
{
    [ObservableProperty]
    private bool isEnabled = true;

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    private string result = "等待激活 / Ready";

    [RelayCommand]
    private void Activate()
    {
        IsSelected = !IsSelected;
        Result = IsSelected ? "Selected 选中" : "Unselected 未选中";
    }
}
