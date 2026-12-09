using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Collections;

internal sealed partial class AutoHeightGridLayoutSample : ObservableObject
{
    private const int SampleCount = 32;
    private const int LongTitleIndex = 2;
    public string[] Items { get; } =
        Enumerable
            .Range(1, SampleCount)
            .Select(index => index == LongTitleIndex ? "Long mixed title 中英文混排的较长标题" : $"Item {index} 条目")
            .ToArray();

    [ObservableProperty]
    private string result = "Ready 就绪";

    [RelayCommand]
    private void Activate(string? value) => Result = "Activated: " + value;
}
