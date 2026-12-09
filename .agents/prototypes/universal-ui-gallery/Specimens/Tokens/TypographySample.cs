using CommunityToolkit.Mvvm.ComponentModel;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Tokens;

internal sealed partial class TypographySample : ObservableObject
{
    [ObservableProperty]
    private string sampleText = "简体中文清晰 Aa 0123456789 — Typography 字阶";
}
