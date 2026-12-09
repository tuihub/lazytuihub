using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Inputs;

internal sealed partial class TokenFieldSample : ObservableObject
{
    public ObservableCollection<string> Tokens { get; } = ["Design 设计", "Review 验收"];

    [ObservableProperty]
    private string draft = "";

    [ObservableProperty]
    private bool isEnabled = true;
}
