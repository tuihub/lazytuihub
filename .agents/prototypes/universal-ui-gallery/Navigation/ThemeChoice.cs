using Avalonia.Styling;

namespace LazyTuiHub.UniversalUi.Gallery.Navigation;

internal sealed record ThemeChoice(string Label, ThemeVariant Variant)
{
    public override string ToString() => Label;
}
